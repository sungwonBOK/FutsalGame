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
        public readonly List<PlayerBallHandler> PublishedOwners = new List<PlayerBallHandler>();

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
    }
}
