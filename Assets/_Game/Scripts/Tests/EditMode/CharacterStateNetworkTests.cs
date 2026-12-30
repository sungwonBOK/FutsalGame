using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class CharacterStateNetworkTests
{
    private readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            Object.DestroyImmediate(go);
        created.Clear();
    }

    [Test]
    public void WithoutANetwork_TheStateOwnsItsStunAndAppliesInvulnerabilityLocally()
    {
        CharacterState state = CreateState();

        state.SetInvulnerable(1f);

        Assert.That(state.HasStunAuthority, Is.True);
        Assert.That(state.IsInvulnerable, Is.True);
    }

    [Test]
    public void WhenTheNetworkSaysAnotherProcessOwnsTheStun_TheStateHasNoStunAuthority()
    {
        CharacterState state = CreateState();
        state.SetNetwork(new FakeNetwork { HasStunAuthority = false });

        Assert.That(state.HasStunAuthority, Is.False);
    }

    [Test]
    public void AHitStunsLocallyAndRoutesTheKnockbackThroughTheNetwork()
    {
        CharacterState state = CreateState();
        FakeNetwork network = new FakeNetwork { RoutesKnockback = true };
        state.SetNetwork(network);

        state.ApplyHit(Vector3.back * 3f, 1f);

        Assert.That(state.IsStunned, Is.True);
        Assert.That(network.RoutedKnockbacks, Is.EqualTo(new[] { Vector3.back * 3f }));
    }

    [Test]
    public void WithStunProtection_AStunIsNeitherExtendedNorRestartedRightAfterItEnds_ButKnockbackStillApplies()
    {
        CharacterState state = CreateState();
        FakeNetwork network = new FakeNetwork { RoutesKnockback = true };
        state.SetNetwork(network);
        state.StunProtectionTime = 0.7f;

        state.ApplyHit(Vector3.back, 1f);
        Assert.That(state.IsStunned, Is.True);
        Assert.That(state.IsStunProtected, Is.True);

        state.MirrorStun(false);
        state.ApplyHit(Vector3.back, 1f);

        Assert.That(state.IsStunned, Is.False);
        Assert.That(network.RoutedKnockbacks, Has.Count.EqualTo(2));
    }

    [Test]
    public void WithoutStunProtection_AHitRightAfterAStunStunsAgain()
    {
        CharacterState state = CreateState();
        state.ApplyHit(Vector3.back, 1f);
        state.MirrorStun(false);

        state.ApplyHit(Vector3.back, 1f);

        Assert.That(state.IsStunned, Is.True);
    }

    [Test]
    public void AnEvadeAppliesInvulnerabilityLocallyAndReportsItToTheNetwork()
    {
        CharacterState state = CreateState();
        FakeNetwork network = new FakeNetwork();
        state.SetNetwork(network);

        state.SetInvulnerable(0.4f);

        Assert.That(state.IsInvulnerable, Is.True);
        Assert.That(network.ReportedInvulnerability, Is.EqualTo(new[] { 0.4f }));
    }

    [Test]
    public void InvulnerabilityReceivedFromTheNetworkIsNotReportedBack()
    {
        CharacterState state = CreateState();
        FakeNetwork network = new FakeNetwork();
        state.SetNetwork(network);

        state.ApplyInvulnerability(0.4f);

        Assert.That(state.IsInvulnerable, Is.True);
        Assert.That(network.ReportedInvulnerability, Is.Empty);
    }

    [Test]
    public void WhenTheNetworkThrows_TheLocalStunAndInvulnerabilityStillApplyAndTheErrorIsLogged()
    {
        CharacterState state = CreateState();
        state.SetNetwork(new FakeNetwork { Throws = true });

        LogAssert.Expect(LogType.Exception, new Regex("network failed on purpose"));
        state.ApplyHit(Vector3.back, 1f);
        LogAssert.Expect(LogType.Exception, new Regex("network failed on purpose"));
        state.SetInvulnerable(1f);

        Assert.That(state.IsStunned, Is.True);
        Assert.That(state.IsInvulnerable, Is.True);
    }

    [Test]
    public void ClearingTheNetworkReturnsToOfflineBehaviour()
    {
        CharacterState state = CreateState();
        FakeNetwork network = new FakeNetwork { HasStunAuthority = false };
        state.SetNetwork(network);

        state.SetNetwork(null);
        state.SetInvulnerable(1f);

        Assert.That(state.HasStunAuthority, Is.True);
        Assert.That(network.ReportedInvulnerability, Is.Empty);
    }

    private CharacterState CreateState()
    {
        GameObject go = new GameObject("Character");
        created.Add(go);
        go.AddComponent<Rigidbody>();
        CharacterState state = go.AddComponent<CharacterState>();
        typeof(CharacterState)
            .GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(state, null);
        return state;
    }

    private sealed class FakeNetwork : ICharacterStateNetwork
    {
        public bool HasStunAuthority { get; set; } = true;
        public bool RoutesKnockback { get; set; }
        public bool Throws { get; set; }
        public readonly List<Vector3> RoutedKnockbacks = new List<Vector3>();
        public readonly List<float> ReportedInvulnerability = new List<float>();

        public bool TryRouteKnockback(Vector3 impulse)
        {
            if (Throws) throw new InvalidOperationException("network failed on purpose");
            RoutedKnockbacks.Add(impulse);
            return RoutesKnockback;
        }

        public void ReportInvulnerability(float duration)
        {
            if (Throws) throw new InvalidOperationException("network failed on purpose");
            ReportedInvulnerability.Add(duration);
        }
    }
}
