using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

public class MatchNetworkTests
{
    private static readonly Vector3 StartPosition = new Vector3(3f, 0f, 0f);
    private static readonly Vector3 GoalPosition = new Vector3(0f, 0f, 20f);

    private readonly List<GameObject> created = new List<GameObject>();
    private GameManager match;
    private Transform character;

    [SetUp]
    public void SetUp()
    {
        GameObject matchObject = Track(new GameObject("Match"));
        match = matchObject.AddComponent<GameManager>();
        Invoke(match, "Awake");
        match.ApplyReplicatedState(GameManager.MatchState.Playing, 0, 0, 60f, false, "");

        character = Track(new GameObject("Character")).transform;
        match.RegisterCharacter(character, StartPosition, Quaternion.identity);
        character.position = new Vector3(-5f, 0f, 5f);
    }

    [TearDown]
    public void TearDown()
    {
        Time.timeScale = 1f;
        foreach (GameObject go in created)
            Object.DestroyImmediate(go);
        created.Clear();
    }

    [Test]
    public void WithoutANetwork_TheMatchHasAuthorityAndAGoalCountsAndResetsLocally()
    {
        Assert.That(match.HasMatchAuthority, Is.True);

        match.GoalScored(true, GoalPosition);

        Assert.That(match.PlayerScore, Is.EqualTo(1));
        Assert.That(character.position, Is.EqualTo(StartPosition));
    }

    [Test]
    public void WithoutAuthority_AGoalIsIgnored()
    {
        FakeMatchNetwork network = new FakeMatchNetwork { HasAuthority = false, IsOnline = true };
        match.SetNetwork(network);

        match.GoalScored(true, GoalPosition);

        Assert.That(match.HasMatchAuthority, Is.False);
        Assert.That(match.PlayerScore, Is.EqualTo(0));
        Assert.That(network.Goals, Is.Empty);
    }

    [Test]
    public void OnlineAuthority_BroadcastsTheGoalPresentation()
    {
        FakeMatchNetwork network = new FakeMatchNetwork { IsOnline = true, BroadcastsGoals = true };
        match.SetNetwork(network);

        match.GoalScored(false, GoalPosition);

        Assert.That(match.OpponentScore, Is.EqualTo(1));
        Assert.That(network.Goals, Is.EqualTo(new[] { false }));
    }

    [Test]
    public void WhenTheGoalBroadcastThrows_TheGoalStillCountsAndTheErrorIsLogged()
    {
        match.SetNetwork(new FakeMatchNetwork { IsOnline = true, ThrowsOnBroadcast = true });

        LogAssert.Expect(LogType.Exception, new Regex("broadcast failed on purpose"));
        match.GoalScored(true, GoalPosition);

        Assert.That(match.PlayerScore, Is.EqualTo(1));
        Assert.That(character.position, Is.EqualTo(StartPosition));
    }

    [Test]
    public void WhenTheCharactersRelayHandlesTheReset_ItIsNotMovedHere()
    {
        FakeRelay relay = character.gameObject.AddComponent<FakeRelay>();
        relay.Handles = true;
        Vector3 before = character.position;

        match.GoalScored(true, GoalPosition);

        Assert.That(relay.Requested, Is.EqualTo(new[] { StartPosition }));
        Assert.That(character.position, Is.EqualTo(before));
    }

    [Test]
    public void WhenTheCharactersRelayDeclines_ItIsResetHere()
    {
        FakeRelay relay = character.gameObject.AddComponent<FakeRelay>();
        relay.Handles = false;

        match.GoalScored(true, GoalPosition);

        Assert.That(character.position, Is.EqualTo(StartPosition));
    }

    [Test]
    public void WhenTheCharactersRelayThrows_ItIsResetHereAndTheErrorIsLogged()
    {
        FakeRelay relay = character.gameObject.AddComponent<FakeRelay>();
        relay.Throws = true;

        LogAssert.Expect(LogType.Exception, new Regex("relay failed on purpose"));
        match.GoalScored(true, GoalPosition);

        Assert.That(character.position, Is.EqualTo(StartPosition));
    }

    [Test]
    public void WhenTheAuthorityCheckThrows_TheMatchIsTreatedAsNotOwnedHere()
    {
        match.SetNetwork(new FakeMatchNetwork { ThrowsOnAuthority = true });

        LogAssert.Expect(LogType.Exception, new Regex("authority failed on purpose"));
        match.GoalScored(true, GoalPosition);

        Assert.That(match.PlayerScore, Is.EqualTo(0));
    }

    [Test]
    public void OnlinePauseDoesNotFreezeTimeButOfflinePauseDoes()
    {
        match.SetNetwork(new FakeMatchNetwork { IsOnline = true });
        Invoke(match, "TogglePause");
        Assert.That(match.IsPaused, Is.True);
        Assert.That(Time.timeScale, Is.EqualTo(1f));

        Invoke(match, "TogglePause");
        match.SetNetwork(null);
        Invoke(match, "TogglePause");
        Assert.That(Time.timeScale, Is.EqualTo(0f));
    }

    private GameObject Track(GameObject go)
    {
        created.Add(go);
        return go;
    }

    private static void Invoke(object target, string methodName)
    {
        target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, null);
    }

    private sealed class FakeMatchNetwork : IMatchNetwork
    {
        private bool hasAuthority = true;
        public bool ThrowsOnAuthority { get; set; }
        public bool IsOnline { get; set; }
        public bool BroadcastsGoals { get; set; }
        public bool ThrowsOnBroadcast { get; set; }
        public readonly List<bool> Goals = new List<bool>();

        public bool HasAuthority
        {
            get
            {
                if (ThrowsOnAuthority) throw new InvalidOperationException("authority failed on purpose");
                return hasAuthority;
            }
            set => hasAuthority = value;
        }

        public bool TryBroadcastGoal(Vector3 goalPosition, bool playerScored)
        {
            if (ThrowsOnBroadcast) throw new InvalidOperationException("broadcast failed on purpose");
            if (!BroadcastsGoals) return false;
            Goals.Add(playerScored);
            return true;
        }
    }

    private sealed class FakeRelay : MonoBehaviour, IKickoffResetRelay
    {
        public bool Handles;
        public bool Throws;
        public readonly List<Vector3> Requested = new List<Vector3>();

        public bool TryRequestKickoffReset(Vector3 position, Quaternion rotation)
        {
            if (Throws) throw new InvalidOperationException("relay failed on purpose");
            Requested.Add(position);
            return Handles;
        }
    }
}
