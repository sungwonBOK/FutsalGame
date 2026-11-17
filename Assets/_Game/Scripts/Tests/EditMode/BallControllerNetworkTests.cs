using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class BallControllerNetworkTests
{
    private GameObject ballObject;
    private GameObject playerObject;
    private BallController ball;
    private PlayerBallHandler player;

    [SetUp]
    public void SetUp()
    {
        ballObject = new GameObject("NetworkTestBall");
        ballObject.AddComponent<SphereCollider>();
        ballObject.AddComponent<Rigidbody>();
        ball = ballObject.AddComponent<BallController>();
        Invoke(ball, "Awake");

        playerObject = new GameObject("Player");
        playerObject.AddComponent<CharacterState>();
        player = playerObject.AddComponent<PlayerBallHandler>();
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(playerObject);
        Object.DestroyImmediate(ballObject);
    }

    [Test]
    public void WithoutANetwork_TheBallHasAuthorityAndCanBeAcquired()
    {
        Assert.That(ball.HasAuthority, Is.True);
        Assert.That(ball.TryAcquire(player), Is.True);
        Assert.That(ball.CurrentOwner, Is.SameAs(player));
    }

    [Test]
    public void WithoutAuthority_TheBallCannotBeAcquiredReleasedOrCleared()
    {
        Assert.That(ball.TryAcquire(player), Is.True);
        ball.SetNetwork(new FakeBallNetwork { HasAuthority = false });

        Assert.That(ball.HasAuthority, Is.False);
        Assert.That(ball.Release(player, Vector3.forward), Is.False);
        ball.ClearOwner();
        Assert.That(ball.CurrentOwner, Is.SameAs(player));

        ball.MirrorOwner(null, ball.PossessionRevision + 1);
        Assert.That(ball.TryAcquire(player), Is.False);
    }

    [Test]
    public void EveryOwnerChangeIsPublishedThroughTheNetwork()
    {
        FakeBallNetwork network = new FakeBallNetwork();
        ball.SetNetwork(network);

        ball.TryAcquire(player);
        ball.Release(player, Vector3.zero);

        Assert.That(network.PublishedOwners, Is.EqualTo(new PlayerBallHandler[] { player, null }));
    }

    [Test]
    public void WhenPublishingThrows_TheOwnerStillChangesAndTheErrorIsLogged()
    {
        ball.SetNetwork(new FakeBallNetwork { ThrowsOnPublish = true });

        LogAssert.Expect(LogType.Exception, new Regex("publish failed on purpose"));
        Assert.That(ball.TryAcquire(player), Is.True);
        LogAssert.Expect(LogType.Exception, new Regex("publish failed on purpose"));
        Assert.That(ball.Release(player, Vector3.forward), Is.True);

        Assert.That(ball.CurrentOwner, Is.Null);
        Assert.That(ball.Body.isKinematic, Is.False);
    }

    [Test]
    public void WhenTheAuthorityCheckThrows_TheBallIsTreatedAsNotOwnedHere()
    {
        ball.SetNetwork(new FakeBallNetwork { ThrowsOnAuthority = true });

        LogAssert.Expect(LogType.Exception, new Regex("authority failed on purpose"));
        Assert.That(ball.TryAcquire(player), Is.False);
        Assert.That(ball.CurrentOwner, Is.Null);
    }

    [Test]
    public void ClearingTheNetworkReturnsToOfflineAuthority()
    {
        FakeBallNetwork network = new FakeBallNetwork { HasAuthority = false };
        ball.SetNetwork(network);

        ball.SetNetwork(null);

        Assert.That(ball.TryAcquire(player), Is.True);
        Assert.That(network.PublishedOwners, Is.Empty);
    }

    [Test]
    public void ResetToReleasesTheOwnerMovesTheBallAndTeleportsItThroughTheNetwork()
    {
        FakeBallNetwork network = new FakeBallNetwork();
        ball.SetNetwork(network);
        Assert.That(ball.TryAcquire(player), Is.True);
        Vector3 centre = new Vector3(0f, 0.5f, 0f);

        ball.ResetTo(centre, Quaternion.identity);

        Assert.That(ball.CurrentOwner, Is.Null);
        Assert.That(ball.Body.isKinematic, Is.False);
        Assert.That(ball.transform.position, Is.EqualTo(centre));
        Assert.That(network.Teleports, Is.EqualTo(new[] { centre }));
    }

    [Test]
    public void ResetToDoesNothingWithoutAuthority()
    {
        ballObject.transform.position = Vector3.one;
        FakeBallNetwork network = new FakeBallNetwork { HasAuthority = false };
        ball.SetNetwork(network);

        ball.ResetTo(Vector3.zero, Quaternion.identity);

        Assert.That(ball.transform.position, Is.EqualTo(Vector3.one));
        Assert.That(network.Teleports, Is.Empty);
    }

    [Test]
    public void WhenTeleportThrows_TheBallIsStillMovedAndTheErrorIsLogged()
    {
        ballObject.transform.position = Vector3.one;
        ball.SetNetwork(new FakeBallNetwork { ThrowsOnTeleport = true });

        LogAssert.Expect(LogType.Exception, new Regex("teleport failed on purpose"));
        ball.ResetTo(Vector3.zero, Quaternion.identity);

        Assert.That(ball.transform.position, Is.EqualTo(Vector3.zero));
    }

    private static void Invoke(object target, string methodName)
    {
        target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, null);
    }

    private sealed class FakeBallNetwork : IBallNetwork
    {
        private bool hasAuthority = true;
        public bool ThrowsOnAuthority { get; set; }
        public bool ThrowsOnPublish { get; set; }
        public bool ThrowsOnTeleport { get; set; }
        public readonly List<PlayerBallHandler> PublishedOwners = new List<PlayerBallHandler>();
        public readonly List<Vector3> Teleports = new List<Vector3>();

        public bool HasAuthority
        {
            get
            {
                if (ThrowsOnAuthority) throw new InvalidOperationException("authority failed on purpose");
                return hasAuthority;
            }
            set => hasAuthority = value;
        }

        public void PublishOwner(BallController source)
        {
            if (ThrowsOnPublish) throw new InvalidOperationException("publish failed on purpose");
            PublishedOwners.Add(source.CurrentOwner);
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (ThrowsOnTeleport) throw new InvalidOperationException("teleport failed on purpose");
            Teleports.Add(position);
        }
    }
}
