using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class CombatTargetingTests
{
    private readonly List<GameObject> created = new List<GameObject>();
    private CharacterState self;
    private CombatTargeting targeting;

    [SetUp]
    public void SetUp()
    {
        self = CreateCharacter("Self", Vector3.zero);
        targeting = new CombatTargeting(self.transform, self);
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            Object.DestroyImmediate(go);
        created.Clear();
    }

    [Test]
    public void FindNearest_ReturnsTheClosestOtherCharacterAndIgnoresSelf()
    {
        CharacterState near = CreateCharacter("Near", new Vector3(0f, 0f, 1f));
        CreateCharacter("Far", new Vector3(0f, 0f, 2.5f));
        Physics.SyncTransforms();

        CharacterState found = targeting.FindNearest(new Vector3(0f, 0f, 0.8f), 3f);

        Assert.That(found, Is.SameAs(near));
    }

    [Test]
    public void FindNearest_ReturnsNullWhenNobodyIsInRange()
    {
        CreateCharacter("Far", new Vector3(0f, 0f, 10f));
        Physics.SyncTransforms();

        Assert.That(targeting.FindNearest(Vector3.forward, 1f), Is.Null);
    }

    [Test]
    public void FindForwardAssistTarget_PicksTheCharacterClosestToTheAimAngle()
    {
        CreateCharacter("Wide", new Vector3(2f, 0f, 2f));
        CharacterState ahead = CreateCharacter("Ahead", new Vector3(0.3f, 0f, 3f));
        CreateCharacter("Behind", new Vector3(0f, 0f, -2f));
        Physics.SyncTransforms();

        CharacterState found = targeting.FindForwardAssistTarget(Vector3.forward, range: 5f, maxAngle: 60f);

        Assert.That(found, Is.SameAs(ahead));
    }

    [Test]
    public void FindForwardAssistTarget_StillFindsACharacterAmongManyOtherColliders()
    {
        for (int i = 0; i < 24; i++)
        {
            GameObject clutter = Track(new GameObject("Clutter" + i));
            clutter.transform.position = new Vector3(-1f + i * 0.05f, 0f, -1f);
            clutter.AddComponent<BoxCollider>();
        }
        CharacterState ahead = CreateCharacter("Ahead", new Vector3(0f, 0f, 2f));
        Physics.SyncTransforms();

        Assert.That(targeting.FindForwardAssistTarget(Vector3.forward, 5f, 45f), Is.SameAs(ahead));
    }

    [Test]
    public void ResolveDirection_WithoutInputFallsBackToFacing()
    {
        self.transform.rotation = Quaternion.LookRotation(Vector3.right);

        Vector3 direction = targeting.ResolveDirection(Vector3.zero, new CombatConfig.AssistSettings(0f, 0f, 0f));

        Assert.That(Vector3.Dot(direction, Vector3.right), Is.GreaterThan(0.99f));
    }

    [Test]
    public void ResolveDirection_BendsTowardAnOpponentSlightlyOffAim()
    {
        CreateCharacter("Target", new Vector3(1f, 0f, 3f));
        Physics.SyncTransforms();

        Vector3 direction = targeting.ResolveDirection(Vector3.forward, new CombatConfig.AssistSettings(5f, 45f, 0.5f));

        Assert.That(direction.x, Is.GreaterThan(0.01f));
        Assert.That(direction.magnitude, Is.EqualTo(1f).Within(1e-4f));
    }

    private CharacterState CreateCharacter(string name, Vector3 position)
    {
        GameObject go = Track(new GameObject(name));
        go.transform.position = position;
        go.AddComponent<SphereCollider>().radius = 0.4f;
        return go.AddComponent<CharacterState>();
    }

    private GameObject Track(GameObject go)
    {
        created.Add(go);
        return go;
    }
}
