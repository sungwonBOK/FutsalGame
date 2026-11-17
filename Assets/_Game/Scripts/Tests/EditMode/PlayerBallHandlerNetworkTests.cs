using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class PlayerBallHandlerNetworkTests
{
    private GameObject ballObject;
    private GameObject playerObject;
    private GameObject matchObject;
    private BallController ball;
    private PlayerBallHandler player;

    [SetUp]
    public void SetUp()
    {
        ballObject = new GameObject("Ball");
        ballObject.AddComponent<SphereCollider>();
        ballObject.AddComponent<Rigidbody>();
        ball = ballObject.AddComponent<BallController>();
        Invoke(ball, "Awake");

        playerObject = new GameObject("Player");
        playerObject.AddComponent<Rigidbody>();
        playerObject.AddComponent<CharacterState>();
        player = playerObject.AddComponent<PlayerBallHandler>();
        Invoke(player, "Awake");

        matchObject = new GameObject("Match");
        matchObject.AddComponent<GameManager>()
            .ApplyReplicatedState(GameManager.MatchState.Playing, 0, 0, 10f, false, "");
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(matchObject);
        Object.DestroyImmediate(playerObject);
        Object.DestroyImmediate(ballObject);
    }

    [Test]
    public void WithoutANetwork_AShotReleasesTheBallHere()
    {
        Assert.That(ball.TryAcquire(player), Is.True);

        player.Shoot(Vector3.forward);

        Assert.That(ball.CurrentOwner, Is.Null);
    }

    [Test]
    public void WhenForwarding_AShotIsSentWithThePossessionRevisionAndTheBallIsKept()
    {
        FakePlayerBallNetwork network = new FakePlayerBallNetwork { ForwardsActions = true };
        player.SetNetwork(network);
        Assert.That(ball.TryAcquire(player), Is.True);
        uint revision = ball.PossessionRevision;

        player.Shoot(Vector3.forward);

        Assert.That(network.Sent, Has.Count.EqualTo(1));
        Assert.That(network.Sent[0].kind, Is.EqualTo(BallActionKind.Shoot));
        Assert.That(network.Sent[0].revision, Is.EqualTo(revision));
        Assert.That(ball.CurrentOwner, Is.SameAs(player));
    }

    [Test]
    public void WhenResolvingHereOnline_TheKickPresentationIsBroadcast()
    {
        FakePlayerBallNetwork network = new FakePlayerBallNetwork { BroadcastsKicks = true };
        player.SetNetwork(network);
        Assert.That(ball.TryAcquire(player), Is.True);

        player.Shoot(Vector3.forward);

        Assert.That(ball.CurrentOwner, Is.Null);
        Assert.That(network.Kicks, Is.EqualTo(new[] { true }));
    }

    [Test]
    public void WhenSendingThrows_TheErrorIsLoggedAndTheBallIsKept()
    {
        player.SetNetwork(new FakePlayerBallNetwork { ForwardsActions = true, Throws = true });
        Assert.That(ball.TryAcquire(player), Is.True);

        LogAssert.Expect(LogType.Exception, new Regex("network failed on purpose"));
        player.Shoot(Vector3.forward);

        Assert.That(ball.CurrentOwner, Is.SameAs(player));
    }

    [Test]
    public void WhenBroadcastingThrows_TheShotStillHappensAndTheErrorIsLogged()
    {
        player.SetNetwork(new FakePlayerBallNetwork { BroadcastsKicks = true, Throws = true });
        Assert.That(ball.TryAcquire(player), Is.True);

        LogAssert.Expect(LogType.Exception, new Regex("network failed on purpose"));
        player.Shoot(Vector3.forward);

        Assert.That(ball.CurrentOwner, Is.Null);
    }

    [Test]
    public void ARequestedActionIsIgnoredWhenTheBallIsNotOwnedHere()
    {
        Assert.That(ball.TryAcquire(player), Is.True);
        ball.SetNetwork(new NoAuthorityBallNetwork());

        player.ExecuteRequestedAction(BallActionKind.Shoot, Vector3.forward, ball.PossessionRevision);

        Assert.That(ball.CurrentOwner, Is.SameAs(player));
    }

    [Test]
    public void ClearingTheNetworkReturnsToOfflineShots()
    {
        FakePlayerBallNetwork network = new FakePlayerBallNetwork { ForwardsActions = true };
        player.SetNetwork(network);
        player.SetNetwork(null);
        Assert.That(ball.TryAcquire(player), Is.True);

        player.Shoot(Vector3.forward);

        Assert.That(ball.CurrentOwner, Is.Null);
        Assert.That(network.Sent, Is.Empty);
    }

    private static void Invoke(object target, string methodName)
    {
        target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, null);
    }

    private sealed class NoAuthorityBallNetwork : IBallNetwork
    {
        public bool HasAuthority => false;
        public void PublishOwner(BallController source) { }
        public void Teleport(Vector3 position, Quaternion rotation) { }
    }

    private sealed class FakePlayerBallNetwork : IPlayerBallNetwork
    {
        public bool ForwardsActions { get; set; }
        public bool RefreshesRemoteSprint { get; set; }
        public bool IsLocalViewer { get; set; } = true;
        public bool BroadcastsKicks { get; set; }
        public bool Throws { get; set; }
        public readonly List<(BallActionKind kind, Vector3 direction, uint revision)> Sent =
            new List<(BallActionKind, Vector3, uint)>();
        public readonly List<bool> Kicks = new List<bool>();

        public void SendAction(BallActionKind kind, Vector3 direction, uint possessionRevision)
        {
            if (Throws) throw new InvalidOperationException("network failed on purpose");
            Sent.Add((kind, direction, possessionRevision));
        }

        public bool TryBroadcastKick(Vector3 direction, bool shot)
        {
            if (Throws) throw new InvalidOperationException("network failed on purpose");
            if (!BroadcastsKicks) return false;
            Kicks.Add(shot);
            return true;
        }

        public bool TryGetRemoteVelocity(out Vector3 velocity)
        {
            velocity = Vector3.zero;
            return false;
        }
    }
}
