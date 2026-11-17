using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class PlayerBallNetworkRelayTests
{
    private PlayerBallNetworkRelay relay;
    private FakeNetwork network;

    [SetUp]
    public void SetUp()
    {
        relay = new PlayerBallNetworkRelay(null);
        network = new FakeNetwork { ForwardsActions = true };
        relay.SetNetwork(network);
    }

    [Test]
    public void WithoutANetwork_EverythingStaysLocal()
    {
        relay.SetNetwork(null);

        relay.Send(BallActionKind.Shoot, Vector3.forward, 1);

        Assert.That(relay.ForwardsActions, Is.False);
        Assert.That(relay.RefreshesRemoteSprint, Is.False);
        Assert.That(relay.IsLocalViewer, Is.True);
        Assert.That(relay.TryBroadcastKick(Vector3.forward, true), Is.False);
        Assert.That(relay.TryGetRemoteVelocity(out _), Is.False);
        Assert.That(network.Sent, Is.Empty);
    }

    [Test]
    public void SprintInputIsSentOnlyWhenItChanges()
    {
        relay.SendSprintIfChanged(true, false, Vector3.forward, 3);
        relay.SendSprintIfChanged(true, false, Vector3.forward, 3);
        relay.SendSprintIfChanged(true, true, Vector3.forward, 3);
        relay.SendSprintIfChanged(false, false, Vector3.forward, 3);

        Assert.That(network.Sent, Is.EqualTo(new[]
        {
            BallActionKind.SprintDribbleOn,
            BallActionKind.SprintDribbleBurstOn,
            BallActionKind.SprintDribbleOff,
        }));
    }

    [Test]
    public void ClearingTheInputMemorySendsTheNextSprintAgain()
    {
        relay.SendSprintIfChanged(true, false, Vector3.forward, 3);

        relay.ClearInputMemory();
        relay.SendSprintIfChanged(true, false, Vector3.forward, 3);

        Assert.That(network.Sent, Is.EqualTo(new[] { BallActionKind.SprintDribbleOn, BallActionKind.SprintDribbleOn }));
    }

    [Test]
    public void ChargeRequestsMapToTheirShotOrPassKinds()
    {
        relay.SendChargeStart(BallChargeAction.Pass, Vector3.forward, 1);
        relay.SendChargeRelease(BallChargeAction.Shot, Vector3.forward, 1);

        Assert.That(network.Sent, Is.EqualTo(new[] { BallActionKind.StartChargePass, BallActionKind.ReleaseChargeShot }));
    }

    [TestCase(BallActionKind.SprintDribbleOn, true, false)]
    [TestCase(BallActionKind.SprintDribbleBurstOn, true, true)]
    [TestCase(BallActionKind.SprintDribbleOff, false, false)]
    public void ARemoteSprintRequestIsRemembered(BallActionKind kind, bool held, bool burst)
    {
        relay.RecordRemoteSprint(kind);

        Assert.That(relay.RemoteSprintHeld, Is.EqualTo(held));
        Assert.That(relay.RemoteBurstSprint, Is.EqualTo(burst));
    }

    [Test]
    public void OnlySprintKindsCountAsSprintInput()
    {
        Assert.That(PlayerBallNetworkRelay.IsSprintInput(BallActionKind.SprintDribbleOff), Is.True);
        Assert.That(PlayerBallNetworkRelay.IsSprintInput(BallActionKind.Shoot), Is.False);
    }

    [Test]
    public void NetworkFailuresAreLoggedAndTreatedAsNotHandled()
    {
        network.Throws = true;

        LogAssert.Expect(LogType.Exception, new Regex("network failed on purpose"));
        relay.Send(BallActionKind.Shoot, Vector3.forward, 1);
        LogAssert.Expect(LogType.Exception, new Regex("network failed on purpose"));
        Assert.That(relay.TryBroadcastKick(Vector3.forward, true), Is.False);
        LogAssert.Expect(LogType.Exception, new Regex("network failed on purpose"));
        Assert.That(relay.TryGetRemoteVelocity(out Vector3 velocity), Is.False);
        Assert.That(velocity, Is.EqualTo(Vector3.zero));
    }

    private sealed class FakeNetwork : IPlayerBallNetwork
    {
        public bool ForwardsActions { get; set; }
        public bool RefreshesRemoteSprint { get; set; }
        public bool IsLocalViewer { get; set; } = true;
        public bool Throws { get; set; }
        public readonly List<BallActionKind> Sent = new List<BallActionKind>();

        public void SendAction(BallActionKind kind, Vector3 direction, uint possessionRevision)
        {
            if (Throws) throw new InvalidOperationException("network failed on purpose");
            Sent.Add(kind);
        }

        public bool TryBroadcastKick(Vector3 direction, bool shot)
        {
            if (Throws) throw new InvalidOperationException("network failed on purpose");
            return true;
        }

        public bool TryGetRemoteVelocity(out Vector3 velocity)
        {
            if (Throws) throw new InvalidOperationException("network failed on purpose");
            velocity = Vector3.one;
            return true;
        }
    }
}
