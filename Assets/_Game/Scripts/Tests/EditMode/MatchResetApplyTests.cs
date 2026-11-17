using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class MatchResetApplyTests
{
    private readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            Object.DestroyImmediate(go);
        created.Clear();
    }

    [TestCase(MatchResetScope.Kickoff)]
    [TestCase(MatchResetScope.NewMatch)]
    public void EveryResettableComponentIsResetWithTheGivenScope(MatchResetScope scope)
    {
        GameObject go = Create("Resettables");
        RecordingResettable first = go.AddComponent<RecordingResettable>();
        RecordingResettable second = go.AddComponent<RecordingResettable>();

        int failures = MatchReset.Apply(go, scope);

        Assert.That(failures, Is.Zero);
        Assert.That(first.Scopes, Is.EqualTo(new[] { scope }));
        Assert.That(second.Scopes, Is.EqualTo(new[] { scope }));
    }

    [Test]
    public void AComponentThatThrowsDoesNotStopTheOthersFromResetting()
    {
        GameObject go = Create("Resettables");
        go.AddComponent<ThrowingResettable>();
        RecordingResettable after = go.AddComponent<RecordingResettable>();
        LogAssert.Expect(LogType.Exception, new Regex("reset failed on purpose"));

        int failures = MatchReset.Apply(go, MatchResetScope.Kickoff);

        Assert.That(failures, Is.EqualTo(1));
        Assert.That(after.Scopes, Is.EqualTo(new[] { MatchResetScope.Kickoff }));
    }

    [Test]
    public void ResettingNothingIsHarmless()
    {
        Assert.That(MatchReset.Apply(null, MatchResetScope.Kickoff), Is.Zero);
    }

    [Test]
    public void AKickoffResetClearsStunRefillsStaminaAndClearsCombatCooldowns()
    {
        GameObject go = CreateCharacter("Player");
        CharacterState state = go.GetComponent<CharacterState>();
        CharacterLocomotion locomotion = go.GetComponent<CharacterLocomotion>();
        CombatController combat = go.GetComponent<CombatController>();
        combat.Punch(Vector3.forward);
        Assert.That(locomotion.TrySpendStamina(locomotion.DodgeCost), Is.True);
        state.ApplyHit(Vector3.zero, 1f);
        Assume.That(state.IsStunned && !combat.IsPunchReady && locomotion.Stamina01 < 1f);

        MatchReset.Apply(go, MatchResetScope.Kickoff);

        Assert.That(state.IsStunned, Is.False);
        Assert.That(locomotion.Stamina01, Is.EqualTo(1f));
        Assert.That(combat.IsPunchReady, Is.True);
    }

    [Test]
    public void ANewMatchEmptiesThePowerGaugeButAKickoffKeepsIt()
    {
        GameObject go = CreateCharacter("Player");
        PowerGauge gauge = go.AddComponent<PowerGauge>();
        SetGauge(gauge, 50f);

        MatchReset.Apply(go, MatchResetScope.Kickoff);
        Assert.That(gauge.CurrentValue, Is.EqualTo(50f));

        MatchReset.Apply(go, MatchResetScope.NewMatch);
        Assert.That(gauge.CurrentValue, Is.Zero);
    }

    [Test]
    public void ANewMatchDisarmsAPreparedPowerActivation()
    {
        GameObject go = Create("Player");
        PowerGauge gauge = go.AddComponent<PowerGauge>();
        PowerActivationController activation = go.AddComponent<PowerActivationController>();
        InvokePrivate(activation, "Awake");
        SetGauge(gauge, 50f);

        MatchReset.Apply(go, MatchResetScope.NewMatch);

        Assert.That(activation.IsArmed, Is.False);
        Assert.That(gauge.CurrentValue, Is.Zero);
    }

    private GameObject Create(string name)
    {
        GameObject go = new GameObject(name);
        created.Add(go);
        return go;
    }

    private GameObject CreateCharacter(string name)
    {
        GameObject go = Create(name);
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
        return go;
    }

    private static void SetGauge(PowerGauge gauge, float value)
    {
        typeof(PowerGauge).GetField("currentValue", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(gauge, value);
    }

    private static void InvokePrivate(object target, string methodName)
    {
        target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, null);
    }
}

public class RecordingResettable : MonoBehaviour, IMatchResettable
{
    public readonly List<MatchResetScope> Scopes = new List<MatchResetScope>();

    public void ResetForMatch(MatchResetScope scope) => Scopes.Add(scope);
}

public class ThrowingResettable : MonoBehaviour, IMatchResettable
{
    public void ResetForMatch(MatchResetScope scope) => throw new InvalidOperationException("reset failed on purpose");
}
