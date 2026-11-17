using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class MatchResetTests
{
    private static string GameManagerPath => Path.Combine(
        Application.dataPath,
        "_Game/Scripts/Runtime/Match/GameManager.cs");

    private static string CameraSwitcherPath => Path.Combine(
        Application.dataPath,
        "_Game/Scripts/Runtime/Camera/CameraViewSwitcher.cs");

    private static string ViewHintPath => Path.Combine(
        Application.dataPath,
        "_Game/Scripts/Runtime/UI/ViewHintUI.cs");

    [Test]
    public void GameManager_UsesThePauseInputAction()
    {
        Assert.That(
            File.ReadAllText(GameManagerPath),
            Does.Contain("GameplayInputAction.Pause"));
    }

    [Test]
    public void CameraViewSwitcher_UsesTheCameraToggleInputAction()
    {
        Assert.That(
            File.ReadAllText(CameraSwitcherPath),
            Does.Contain("GameplayInputAction.ToggleLegacyCamera"));
    }

    [Test]
    public void CameraViewSwitcher_TogglesExclusiveActionAndLegacyCameraOwnership()
    {
        GameObject target = new GameObject("Camera Target");
        GameObject cameraObject = new GameObject("Camera");
        cameraObject.SetActive(false);

        try
        {
            cameraObject.AddComponent<Camera>();
            ThirdPersonActionCamera actionCamera = cameraObject.AddComponent<ThirdPersonActionCamera>();
            CameraViewSwitcher switcher = cameraObject.AddComponent<CameraViewSwitcher>();
            typeof(CameraViewSwitcher)
                .GetField("target", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(switcher, target.transform);
            cameraObject.SetActive(true);
            InvokePrivate(switcher, "Awake");

            InvokePrivate(switcher, "ToggleCameraOwner");

            Assert.That(actionCamera.enabled, Is.False);
            Assert.That(switcher.IsThirdPerson, Is.True);

            InvokePrivate(switcher, "ToggleCameraOwner");

            Assert.That(actionCamera.enabled, Is.True);
            Assert.That(switcher.IsThirdPerson, Is.False);
        }
        finally
        {
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(target);
        }
    }

    [Test]
    public void ViewHintUI_UsesTheCameraToggleBindingDisplay()
    {
        Assert.That(
            File.ReadAllText(ViewHintPath),
            Does.Contain("GetBindingDisplayString"));
    }

    [TestCase(32f, 1f, 0f, false)]
    [TestCase(0f, 1f, 17f, false)]
    [TestCase(32f, -4f, 0f, true)]
    [TestCase(0f, 26f, 17f, true)]
    public void FreeBallDuringPlay_ResetsOnlyOutsideHeightLimits(float x, float y, float z, bool shouldReset)
    {
        GameObject managerObject = new GameObject("Game Manager");
        GameObject ballObject = new GameObject("Test Ball");

        try
        {
            GameManager manager = managerObject.AddComponent<GameManager>();
            Rigidbody ball = ballObject.AddComponent<Rigidbody>();
            typeof(GameManager)
                .GetField("ball", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(manager, ball);
            typeof(GameManager)
                .GetField("autoStartMatch", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(manager, false);
            typeof(GameManager)
                .GetField("matchHasBegun", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(manager, true);
            InvokePrivate(manager, "Start");
            manager.ApplyReplicatedState(GameManager.MatchState.Playing, 0, 0, 180f, false, "");

            Vector3 position = new Vector3(x, y, z);
            ball.position = position;
            InvokePrivate(manager, "Update");

            Assert.That(ball.position, Is.EqualTo(shouldReset ? Vector3.zero : position));
        }
        finally
        {
            Object.DestroyImmediate(ballObject);
            Object.DestroyImmediate(managerObject);
        }
    }

    [Test]
    public void ResetCharacter_RestoresMobilityState()
    {
        GameObject managerObject = new GameObject("Game Manager");
        GameObject player = new GameObject("Player");

        try
        {
            player.AddComponent<Rigidbody>();
            player.AddComponent<CharacterState>();
            CharacterMotor motor = player.AddComponent<CharacterMotor>();
            CharacterLocomotion locomotion = player.AddComponent<CharacterLocomotion>();
            InvokePrivate(motor, "Awake");
            InvokePrivate(locomotion, "Awake");
            Assert.That(locomotion.TryDodge(Vector3.right), Is.True);

            KickoffResetter resetter = new KickoffResetter(null);
            resetter.Register(player.transform, Vector3.zero, Quaternion.identity);
            resetter.ResetCharacters();

            Assert.That(locomotion.Stamina01, Is.EqualTo(1f));
            Assert.That(locomotion.IsDodging, Is.False);
            Assert.That(locomotion.CanDodge, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(player);
            Object.DestroyImmediate(managerObject);
        }
    }

    private static void InvokePrivate(object target, string methodName, params object[] arguments)
    {
        target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, arguments);
    }
}
