using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class CombatHitRulesTests
{
    private readonly List<Object> created = new List<Object>();
    private CombatConfig config;

    [SetUp]
    public void SetUp()
    {
        config = ScriptableObject.CreateInstance<CombatConfig>();
        created.Add(config);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in created)
            Object.DestroyImmediate(o);
        created.Clear();
    }

    [Test]
    public void PunchProfileComesFromTheBasicPunchDefinition()
    {
        config.TryGetAction(CombatActionId.BasicPunch, out CombatActionDefinition punch);

        Assert.That(CombatHitRules.TryGetProfile(config, CombatActionKind.Punch, out CombatHitProfile profile), Is.True);

        Assert.That(profile.Kind, Is.EqualTo(CombatActionKind.Punch));
        Assert.That(profile.KnockbackForce, Is.EqualTo(punch.knockbackForce));
        Assert.That(profile.StunDuration, Is.EqualTo(punch.hitStunTime));
        Assert.That(profile.ReleasesBall, Is.EqualTo(punch.releaseBallOnHit));
        Assert.That(profile.BallKnockbackForce, Is.EqualTo(punch.ballKnockbackForce));
        Assert.That(profile.Defense, Is.EqualTo(CombatDefenseKind.Attack));
        Assert.That(profile.AwardsPower, Is.True);
        Assert.That(profile.GainSource, Is.EqualTo(PowerGaugeGainSource.BasicPunchHit));
    }

    [Test]
    public void CrossPunchProfileComesFromTheCrossPunchDefinition()
    {
        config.TryGetAction(CombatActionId.CrossPunch, out CombatActionDefinition cross);

        Assert.That(CombatHitRules.TryGetProfile(config, CombatActionKind.CrossPunch, out CombatHitProfile profile), Is.True);

        Assert.That(profile.KnockbackForce, Is.EqualTo(cross.knockbackForce));
        Assert.That(profile.StunDuration, Is.EqualTo(cross.hitStunTime));
        Assert.That(profile.ReleasesBall, Is.EqualTo(cross.releaseBallOnHit));
        Assert.That(profile.BallKnockbackForce, Is.EqualTo(cross.ballKnockbackForce));
        Assert.That(profile.Defense, Is.EqualTo(CombatDefenseKind.Attack));
        Assert.That(profile.GainSource, Is.EqualTo(PowerGaugeGainSource.CrossPunchHit));
    }

    [Test]
    public void SlideTackleProfileComesFromTheTackleSettingsAndAlwaysReleasesTheBall()
    {
        Assert.That(CombatHitRules.TryGetProfile(config, CombatActionKind.SlideTackle, out CombatHitProfile profile), Is.True);

        Assert.That(profile.KnockbackForce, Is.EqualTo(config.Tackle.knockbackForce));
        Assert.That(profile.StunDuration, Is.EqualTo(config.Tackle.hitStunTime));
        Assert.That(profile.ReleasesBall, Is.True);
        Assert.That(profile.BallKnockbackForce, Is.EqualTo(config.Tackle.ballKnockForce));
        Assert.That(profile.Defense, Is.EqualTo(CombatDefenseKind.Tackle));
        Assert.That(profile.GainSource, Is.EqualTo(PowerGaugeGainSource.SlideTackleHit));
    }

    [Test]
    public void PowerStunIsAnUnblockableFixedStunWithoutKnockbackRewardOrHitPresentation()
    {
        Assert.That(CombatHitRules.TryGetProfile(config, CombatActionKind.PowerStun, out CombatHitProfile profile), Is.True);

        Assert.That(profile.KnockbackForce, Is.Zero);
        Assert.That(profile.StunDuration, Is.EqualTo(CombatHitRules.PowerStunDuration));
        Assert.That(profile.ReleasesBall, Is.False);
        Assert.That(profile.Defense, Is.EqualTo(CombatDefenseKind.Unblockable));
        Assert.That(profile.AwardsPower, Is.False);
        Assert.That(profile.HasHitPresentation, Is.False);
    }

    [TestCase(CombatActionKind.Punch)]
    [TestCase(CombatActionKind.CrossPunch)]
    [TestCase(CombatActionKind.SlideTackle)]
    public void StrikesPlayTheirHitPresentation(CombatActionKind kind)
    {
        CombatHitRules.TryGetProfile(config, kind, out CombatHitProfile profile);

        Assert.That(profile.HasHitPresentation, Is.True);
    }

    [Test]
    public void GrabHasNoHitProfile()
    {
        Assert.That(CombatHitRules.TryGetProfile(config, CombatActionKind.Grab, out _), Is.False);
    }

    [TestCase(CombatActionKind.Punch)]
    [TestCase(CombatActionKind.SlideTackle)]
    public void ABlockingVictimBlocksABlockableAttack(CombatActionKind kind)
    {
        CharacterState victim = CreateVictim(Vector3.forward);
        DefenseController defense = victim.GetComponent<DefenseController>();
        Assert.That(defense.TryStartDefense(), Is.True);
        CombatHitRules.TryGetProfile(config, kind, out CombatHitProfile profile);

        CombatHitOutcome outcome = CombatHitRules.CheckDefense(profile, victim, defense, Vector3.zero);

        Assert.That(outcome, Is.EqualTo(CombatHitOutcome.Blocked));
        Assert.That(defense.IsDefending, Is.False);
    }

    [Test]
    public void PowerStunIgnoresTheBlockAndLeavesTheDefenseWindowOpen()
    {
        CharacterState victim = CreateVictim(Vector3.forward);
        DefenseController defense = victim.GetComponent<DefenseController>();
        Assert.That(defense.TryStartDefense(), Is.True);
        CombatHitRules.TryGetProfile(config, CombatActionKind.PowerStun, out CombatHitProfile profile);

        CombatHitOutcome outcome = CombatHitRules.CheckDefense(profile, victim, defense, Vector3.zero);

        Assert.That(outcome, Is.EqualTo(CombatHitOutcome.Hit));
        Assert.That(defense.IsDefending, Is.True);
    }

    [TestCase(CombatActionKind.Punch)]
    [TestCase(CombatActionKind.PowerStun)]
    public void AnInvulnerableVictimEvadesAndIsNotified(CombatActionKind kind)
    {
        CharacterState victim = CreateVictim(Vector3.forward);
        victim.SetInvulnerable(1f);
        CombatHitRules.TryGetProfile(config, kind, out CombatHitProfile profile);

        CombatHitOutcome outcome = CombatHitRules.CheckDefense(profile, victim, victim.GetComponent<DefenseController>(), Vector3.zero);

        Assert.That(outcome, Is.EqualTo(CombatHitOutcome.Evaded));
        Assert.That(victim.LastEvadeTime, Is.EqualTo(Time.time));
    }

    [Test]
    public void AnUnguardedVictimIsHit()
    {
        CharacterState victim = CreateVictim(Vector3.forward);
        CombatHitRules.TryGetProfile(config, CombatActionKind.Punch, out CombatHitProfile profile);

        CombatHitOutcome outcome = CombatHitRules.CheckDefense(profile, victim, null, Vector3.zero);

        Assert.That(outcome, Is.EqualTo(CombatHitOutcome.Hit));
        Assert.That(victim.LastEvadeTime, Is.LessThan(Time.time));
    }

    [Test]
    public void HitGeometryPointsFromTheAttackerToTheVictimOnTheGround()
    {
        CombatHitRules.GetHitGeometry(
            new Vector3(3f, 2f, 0f), new Vector3(1f, 0f, 0f), Vector3.forward,
            out Vector3 direction, out Vector3 hitPosition);

        Assert.That(direction, Is.EqualTo(Vector3.right));
        Assert.That(hitPosition, Is.EqualTo(new Vector3(3f, 2f, 0f) + Vector3.up - Vector3.right * 0.3f));
    }

    [Test]
    public void HitGeometryUsesTheFallbackWhenBothStandOnTheSameSpot()
    {
        CombatHitRules.GetHitGeometry(
            Vector3.zero, new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, -2f),
            out Vector3 direction, out _);

        Assert.That(direction, Is.EqualTo(Vector3.back));
    }

    [Test]
    public void ABallKnockedLooseFliesAlongTheHitDirectionWithALift()
    {
        Vector3 impulse = CombatHitRules.GetBallReleaseImpulse(Vector3.right, 6f);

        Assert.That(Vector3.Distance(impulse, new Vector3(6f, 1.8f, 0f)), Is.LessThan(0.0001f));
    }

    private CharacterState CreateVictim(Vector3 position)
    {
        GameObject go = new GameObject("Victim");
        created.Add(go);
        go.transform.position = position;
        go.AddComponent<Rigidbody>();
        go.AddComponent<SphereCollider>();
        CharacterState state = go.AddComponent<CharacterState>();
        CharacterMotor motor = go.AddComponent<CharacterMotor>();
        CharacterLocomotion locomotion = go.AddComponent<CharacterLocomotion>();
        if (!go.TryGetComponent(out DefenseController defense))
            defense = go.AddComponent<DefenseController>();
        InvokePrivate(state, "Awake");
        InvokePrivate(motor, "Awake");
        InvokePrivate(locomotion, "Awake");
        InvokePrivate(defense, "Awake");
        return state;
    }

    private static void InvokePrivate(object target, string methodName)
    {
        MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
        method?.Invoke(target, null);
    }
}
