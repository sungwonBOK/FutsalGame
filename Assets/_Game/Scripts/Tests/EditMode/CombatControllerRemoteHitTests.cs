using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

/// <summary>네트워크 수신 쪽이 쓰는, 네트워크를 모르는 CombatController 공개 메서드.</summary>
public class CombatControllerRemoteHitTests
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
    public void ApplyHitToSelfStunsThisPlayerWithTheProfileStun()
    {
        CombatController victim = CreateCombatant("Victim", Vector3.zero);
        CombatHitRules.TryGetProfile(victim.Config, CombatActionKind.Punch, out CombatHitProfile profile);

        victim.ApplyHitToSelf(Vector3.back, profile);

        Assert.That(victim.GetComponent<CharacterState>().IsStunned, Is.True);
    }

    [TestCase(CombatActionKind.Punch)]
    [TestCase(CombatActionKind.CrossPunch)]
    [TestCase(CombatActionKind.SlideTackle)]
    public void AConfirmedContactHitsTheTarget(CombatActionKind kind)
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();

        Assert.That(attacker.TryResolveConfirmedContact(target, kind), Is.True);

        Assert.That(target.IsStunned, Is.True);
    }

    [TestCase(CombatActionKind.PowerStun)]
    [TestCase(CombatActionKind.Grab)]
    public void OnlyStrikesCanBeConfirmedAsContacts(CombatActionKind kind)
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();

        Assert.That(attacker.TryResolveConfirmedContact(target, kind), Is.False);
        Assert.That(target.IsStunned, Is.False);
    }

    [Test]
    public void ASecondConfirmedContactWithinTheCooldownIsIgnoredUntilTheMatchResets()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState first = CreateCombatant("First", Vector3.forward).GetComponent<CharacterState>();
        CharacterState second = CreateCombatant("Second", Vector3.right).GetComponent<CharacterState>();
        Assert.That(attacker.TryResolveConfirmedContact(first, CombatActionKind.Punch), Is.True);

        Assert.That(attacker.TryResolveConfirmedContact(second, CombatActionKind.Punch), Is.False);
        Assert.That(second.IsStunned, Is.False);

        attacker.ResetCombatState();

        Assert.That(attacker.TryResolveConfirmedContact(second, CombatActionKind.Punch), Is.True);
        Assert.That(second.IsStunned, Is.True);
    }

    [Test]
    public void AStunnedAttackerCannotConfirmAContact()
    {
        CombatController attacker = CreateCombatant("Attacker", Vector3.zero);
        CharacterState target = CreateCombatant("Target", Vector3.forward).GetComponent<CharacterState>();
        attacker.GetComponent<CharacterState>().ApplyHit(Vector3.zero, 1f);

        Assert.That(attacker.TryResolveConfirmedContact(target, CombatActionKind.Punch), Is.False);
        Assert.That(target.IsStunned, Is.False);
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
}
