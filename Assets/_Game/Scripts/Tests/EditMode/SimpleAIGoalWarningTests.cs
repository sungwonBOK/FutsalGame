using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class SimpleAIGoalWarningTests
{
    private static readonly Regex MissingGoalWarning = new Regex("Attack Goal");

    private GameObject aiObject;
    private GameObject goalObject;
    private SimpleAIController ai;

    [SetUp]
    public void SetUp()
    {
        aiObject = new GameObject("AI");
        aiObject.AddComponent<Rigidbody>();
        aiObject.AddComponent<CharacterState>();
        ai = aiObject.AddComponent<SimpleAIController>();
        goalObject = new GameObject("Goal");
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(aiObject);
        Object.DestroyImmediate(goalObject);
    }

    [Test]
    public void CreatingAnAiBeforeItsGoalsAreConfigured_DoesNotWarn()
    {
        Invoke(ai, "Awake");

        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void AnAiWhoseGoalsAreConfiguredAfterCreation_NeverWarns()
    {
        Invoke(ai, "Awake");
        ai.ConfigureGoals(goalObject.transform, null);

        Vector3 aim = (Vector3)Invoke(ai, "PickAimPoint");

        Assert.That(aim.x, Is.EqualTo(goalObject.transform.position.x));
        LogAssert.NoUnexpectedReceived();
    }

    [Test]
    public void AnAiThatNeedsAMissingGoal_WarnsOnlyOnce()
    {
        Invoke(ai, "Awake");

        LogAssert.Expect(LogType.Warning, MissingGoalWarning);
        Invoke(ai, "PickAimPoint");
        Invoke(ai, "PickAimPoint");

        LogAssert.NoUnexpectedReceived();
    }

    private static object Invoke(object target, string methodName)
    {
        return target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, null);
    }
}
