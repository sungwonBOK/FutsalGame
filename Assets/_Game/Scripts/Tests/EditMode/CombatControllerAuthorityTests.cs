using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class CombatControllerAuthorityTests
{
    private readonly List<GameObject> created = new List<GameObject>();
    private readonly List<Object> createdAssets = new List<Object>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            Object.DestroyImmediate(go);
        created.Clear();
        foreach (Object asset in createdAssets)
            Object.DestroyImmediate(asset);
        createdAssets.Clear();
    }

    [Test]
    public void WithoutAnInjectedAuthority_PunchStillStunsTheTargetInFront()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.True);
    }

    [Test]
    public void WhenTheAuthorityHandlesThePunchElsewhere_TheTargetInFrontIsNotHitHere()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        FakeCombatAuthority authority = new FakeCombatAuthority { NextResult = CombatSubmitResult.HandledElsewhere };
        attacker.SetAuthority(authority);
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.False);
    }

    [Test]
    public void WhenTheAuthorityResolvesHere_TheHitIsAppliedAndItsPresentationAndRewardGoThroughTheAuthority()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        FakeCombatAuthority authority = new FakeCombatAuthority { NextResult = CombatSubmitResult.ResolveHere };
        attacker.SetAuthority(authority);
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.True);
        Assert.That(authority.Submitted, Has.Count.EqualTo(1));
        Assert.That(authority.Submitted[0].kind, Is.EqualTo(CombatActionKind.Punch));
        Assert.That(authority.PublishedVictims, Is.EqualTo(new[] { target }));
        Assert.That(authority.Awarded, Is.EqualTo(new[] { PowerGaugeGainSource.BasicPunchHit }));
    }

    [Test]
    public void ABlockedPunch_IsPublishedThroughTheAuthorityInsteadOfAHit()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CombatController defender = CreateCombatant("Target", Vector3.forward);
        FakeCombatAuthority authority = new FakeCombatAuthority();
        attacker.SetAuthority(authority);
        // 게스트가 알린 방어는 호스트 복제본에서 스태미나 없이 열린다.
        defender.GetComponent<DefenseController>().MirrorDefense(true);
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);

        CharacterState target = defender.GetComponent<CharacterState>();
        Assert.That(target.IsStunned, Is.False);
        Assert.That(authority.BlockedVictims, Is.EqualTo(new[] { target }));
        Assert.That(authority.PublishedVictims, Is.Empty);
    }

    [Test]
    public void APunch_LandsWhereTheAttackerFacesAtContact()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState front = CreateCombatant("Front", Vector3.forward).GetComponent<CharacterState>();
        CharacterState back = CreateCombatant("Back", Vector3.back).GetComponent<CharacterState>();
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        Physics.SyncTransforms();
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(front.IsStunned, Is.False);
        Assert.That(back.IsStunned, Is.True);
    }

    [Test]
    public void ASlideReplacesAPunchThatHasNotLanded_AndNoPunchStartsWhileSliding()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.SlideTackle(Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.False);
        Assert.That(attacker.TryCrossPunch(Vector3.forward), Is.False);
    }

    [TestCase(CombatActionKind.CrossPunch)]
    [TestCase(CombatActionKind.SlideTackle)]
    [TestCase(CombatActionKind.PowerStun)]
    public void EachActionIsSubmittedToTheAuthorityAndNotResolvedHereWhenHandledElsewhere(CombatActionKind kind)
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward * 0.5f).GetComponent<CharacterState>();
        FakeCombatAuthority authority = new FakeCombatAuthority
        {
            NextResult = CombatSubmitResult.HandledElsewhere,
            CanResolveHitsValue = false,
        };
        attacker.SetAuthority(authority);
        Physics.SyncTransforms();

        Perform(attacker, kind, Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);
        InvokePrivate(attacker, "FixedUpdate");

        Assert.That(authority.Submitted, Has.Count.EqualTo(1));
        Assert.That(authority.Submitted[0].kind, Is.EqualTo(kind));
        Assert.That(authority.Submitted[0].requested, Is.EqualTo(Vector3.forward));
        Assert.That(target.IsStunned, Is.False);
    }

    [Test]
    public void APunchOnCooldownIsNotSubmittedAgain()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        FakeCombatAuthority authority = new FakeCombatAuthority { NextResult = CombatSubmitResult.HandledElsewhere };
        attacker.SetAuthority(authority);

        attacker.Punch(Vector3.forward);
        attacker.Punch(Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(authority.Submitted, Has.Count.EqualTo(1));
    }

    [TestCase(CombatSubmitResult.HandledElsewhere, true)]
    [TestCase(CombatSubmitResult.Rejected, false)]
    public void PowerStunReportsWhetherTheActionStartedElsewhere(CombatSubmitResult result, bool expected)
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        attacker.SetAuthority(new FakeCombatAuthority { NextResult = result });

        Assert.That(attacker.TryPowerStun(Vector3.forward), Is.EqualTo(expected));
    }

    [TestCase(CombatActionKind.Punch)]
    [TestCase(CombatActionKind.CrossPunch)]
    public void APunchHitsWhenTheFistLandsAndNotWhenTheButtonIsPressed(CombatActionKind kind)
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        FakeCombatAuthority authority = new FakeCombatAuthority();
        attacker.SetAuthority(authority);
        Physics.SyncTransforms();
        float contactTime = attacker.Config.GetContactTime(kind);
        Assume.That(contactTime, Is.GreaterThan(0.05f));

        Perform(attacker, kind, Vector3.forward);
        attacker.ResolveDueMelee(Time.time + contactTime - 0.02f);
        Assert.That(authority.PublishedVictims, Is.Empty);
        Assert.That(target.IsStunned, Is.False);

        attacker.ResolveDueMelee(Time.time + contactTime);
        attacker.ResolveDueMelee(Time.time + contactTime + 0.02f);
        Assert.That(authority.PublishedVictims, Is.EqualTo(new[] { target }));
        Assert.That(target.IsStunned, Is.True);
    }

    [Test]
    public void APunchMissesATargetThatLeftBeforeTheFistLands()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        target.transform.position = Vector3.forward * 6f;
        Physics.SyncTransforms();
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.False);
    }

    [Test]
    public void AnAttackerStunnedBeforeTheFistLandsDoesNotHit()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.GetComponent<CharacterState>().ApplyHit(Vector3.zero, 1f);
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.False);
    }

    [Test]
    public void AKickoffResetDropsAPunchThatHasNotLanded()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.ResetCombatState();
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.False);
    }

    [Test]
    public void ASlideHitsOnlyAfterTheLegIsOut()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward * 0.5f).GetComponent<CharacterState>();
        Physics.SyncTransforms();
        float contactTime = attacker.Config.GetContactTime(CombatActionKind.SlideTackle);
        Assume.That(contactTime, Is.GreaterThan(0.02f));

        attacker.SlideTackle(Vector3.forward);
        attacker.ResolveSlideContacts(Time.time + contactTime - 0.02f);
        Assert.That(target.IsStunned, Is.False);

        attacker.ResolveSlideContacts(Time.time + contactTime);
        Assert.That(target.IsStunned, Is.True);
    }

    [Test]
    public void ClearingTheAuthorityReturnsToOfflineResolution()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        attacker.SetAuthority(new FakeCombatAuthority { NextResult = CombatSubmitResult.HandledElsewhere });
        attacker.SetAuthority(null);
        Physics.SyncTransforms();

        attacker.Punch(Vector3.forward);
        attacker.ResolveDueMelee(Time.time + 1f);

        Assert.That(target.IsStunned, Is.True);
    }

    [Test]
    public void WithoutAnInjectedAuthority_GrabHoldsTheTargetInFront()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CombatController target = CreateCombatant("Target", Vector3.forward);
        Physics.SyncTransforms();

        Assert.That(attacker.TryGrab(Vector3.forward), Is.True);

        Assert.That(target.IsHeldByGrab, Is.True);
    }

    [Test]
    public void WhenTheAuthorityHandlesTheGrabElsewhere_NoLocalGrabStarts()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CombatController target = CreateCombatant("Target", Vector3.forward);
        FakeCombatAuthority authority = new FakeCombatAuthority { NextResult = CombatSubmitResult.HandledElsewhere };
        attacker.SetAuthority(authority);
        Physics.SyncTransforms();

        Assert.That(attacker.TryGrab(Vector3.forward), Is.True);

        Assert.That(authority.Submitted, Has.Count.EqualTo(1));
        Assert.That(authority.Submitted[0].kind, Is.EqualTo(CombatActionKind.Grab));
        Assert.That(target.IsHeldByGrab, Is.False);
    }

    [Test]
    public void WhenTheAuthorityRejectsTheGrab_NothingStarts()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CombatController target = CreateCombatant("Target", Vector3.forward);
        attacker.SetAuthority(new FakeCombatAuthority { NextResult = CombatSubmitResult.Rejected });
        Physics.SyncTransforms();

        Assert.That(attacker.TryGrab(Vector3.forward), Is.False);
        Assert.That(target.IsHeldByGrab, Is.False);
    }

    [Test]
    public void CancellingAGrabNotifiesTheAuthority()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CreateCombatant("Target", Vector3.forward);
        UseConfigWithoutGrabCancelDelay(attacker);
        FakeCombatAuthority authority = new FakeCombatAuthority();
        attacker.SetAuthority(authority);
        Physics.SyncTransforms();
        Assert.That(attacker.TryGrab(Vector3.forward), Is.True);

        Assert.That(attacker.TryCancelGrab(), Is.True);

        Assert.That(authority.GrabCancelledCount, Is.EqualTo(1));
    }

    [TestCase(false, true)]
    [TestCase(true, false)]
    public void AHeldPlayerEscapesOnlyWhenTheAuthorityAllowsIt(bool allowsEscape, bool stillHeld)
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CombatController target = CreateCombatant("Target", Vector3.forward);
        target.SetAuthority(new FakeCombatAuthority { AllowsLocalGrabEscapeValue = allowsEscape });
        Physics.SyncTransforms();
        Assert.That(attacker.TryGrab(Vector3.forward), Is.True);

        target.TryEscapeGrab(Vector3.back);

        Assert.That(target.IsHeldByGrab, Is.EqualTo(stillHeld));
    }

    [Test]
    public void OfflineGrabHasNoActionPresentationOfItsOwn()
    {
        Assert.That(OfflineCombatAuthority.HasActionPresentation(CombatActionKind.Grab), Is.False);
    }

    private void UseConfigWithoutGrabCancelDelay(CombatController combat)
    {
        CombatConfig config = ScriptableObject.CreateInstance<CombatConfig>();
        createdAssets.Add(config);
        CombatConfig.GrabSettings grab = config.Grab;
        config.Grab = new CombatConfig.GrabSettings(
            grab.range, grab.radius, grab.duration, 0f, grab.holderMovementMultiplier, grab.animationSpeed);
        typeof(CombatController)
            .GetField("config", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(combat, config);
    }

    private static void Perform(CombatController combat, CombatActionKind kind, Vector3 direction)
    {
        switch (kind)
        {
            case CombatActionKind.Punch: combat.Punch(direction); break;
            case CombatActionKind.CrossPunch: combat.CrossPunch(direction); break;
            case CombatActionKind.SlideTackle: combat.SlideTackle(direction); break;
            case CombatActionKind.PowerStun: combat.TryPowerStun(direction); break;
        }
    }

    private CombatController CreateCombatant(string name, Vector3 position)
    {
        GameObject go = new GameObject(name);
        created.Add(go);
        go.transform.position = position;
        go.AddComponent<Rigidbody>();
        go.AddComponent<SphereCollider>();
        CharacterState state = go.AddComponent<CharacterState>();
        CharacterMotor motor = go.AddComponent<CharacterMotor>();
        CharacterLocomotion locomotion = go.AddComponent<CharacterLocomotion>();
        CombatController combat = go.AddComponent<CombatController>();

        InvokePrivate(state, "Awake");
        InvokePrivate(motor, "Awake");
        InvokePrivate(locomotion, "Awake");
        InvokePrivate(combat, "Awake");
        InvokePrivate(go.GetComponent<DefenseController>(), "Awake");
        InvokePrivate(go.GetComponent<GrabController>(), "Awake");
        return combat;
    }

    private static void InvokePrivate(object target, string methodName)
    {
        target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, null);
    }

    /// <summary>네트워크 경계를 대신하는 가짜 권한. 제출된 동작과 피격 결과를 기록한다.</summary>
    private sealed class FakeCombatAuthority : ICombatAuthority
    {
        public CombatSubmitResult NextResult = CombatSubmitResult.ResolveHere;
        public bool CanResolveHitsValue = true;
        public readonly List<(CombatActionKind kind, Vector3 locked, Vector3 requested)> Submitted =
            new List<(CombatActionKind, Vector3, Vector3)>();
        public readonly List<CharacterState> PublishedVictims = new List<CharacterState>();
        public readonly List<PowerGaugeGainSource> Awarded = new List<PowerGaugeGainSource>();

        public bool CanResolveHits => CanResolveHitsValue;

        public CombatSubmitResult Submit(CombatActionKind kind, Vector3 lockedDirection, Vector3 requestedDirection)
        {
            Submitted.Add((kind, lockedDirection, requestedDirection));
            return NextResult;
        }

        public void PublishHit(CharacterState victim, Vector3 hitPosition, Vector3 hitDirection) =>
            PublishedVictims.Add(victim);

        public readonly List<CharacterState> BlockedVictims = new List<CharacterState>();

        public void PublishBlock(CharacterState victim, Vector3 attackerPosition) => BlockedVictims.Add(victim);

        public void AwardPower(PowerGaugeGainSource source) => Awarded.Add(source);

        public bool AllowsLocalGrabEscapeValue = true;
        public int GrabCancelledCount;

        public bool AllowsLocalGrabEscape => AllowsLocalGrabEscapeValue;

        public void NotifyGrabCancelled() => GrabCancelledCount++;
    }
}
