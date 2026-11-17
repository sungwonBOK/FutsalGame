using NUnit.Framework;
using System.Reflection;
using UnityEngine;

public class PlayerBallPossessionTests
{
    [Test]
    public void BallChangesPossessionRevisionOnReleaseAndReacquisition()
    {
        uint firstRevision = ball.PossessionRevision;
        Assert.That(ball.TryAcquire(owner), Is.True);
        uint acquiredRevision = ball.PossessionRevision;
        Assert.That(ball.Release(owner, Vector3.zero), Is.True);
        Assert.That(ball.TryAcquire(owner), Is.True);

        Assert.That(acquiredRevision, Is.Not.EqualTo(firstRevision));
        Assert.That(ball.PossessionRevision, Is.Not.EqualTo(acquiredRevision));
    }

    [Test]
    public void DelayedShotOrTackleCannotReleaseAReacquiredBall()
    {
        InvokePrivateMethod(owner, "Awake");
        GameObject matchObject = new GameObject("Match");
        try
        {
            GameManager match = matchObject.AddComponent<GameManager>();
            match.ApplyReplicatedState(GameManager.MatchState.Playing, 0, 0, 10f, false, "");
            CombatController combat = playerObject.AddComponent<CombatController>();
            NetworkCombatReceiver receiver = new NetworkCombatReceiver(null, combat);

            Assert.That(ball.TryAcquire(owner), Is.True);
            uint staleRevision = ball.PossessionRevision;
            Assert.That(ball.Release(owner, Vector3.zero), Is.True);
            Assert.That(ball.TryAcquire(owner), Is.True);

            owner.ExecuteRequestedAction(BallActionKind.Shoot, Vector3.forward, staleRevision);
            receiver.ApplyConfirmedBallHit(CombatActionKind.SlideTackle, Vector3.back, staleRevision);
            Assert.That(ball.CurrentOwner, Is.SameAs(owner));

            receiver.ApplyConfirmedBallHit(CombatActionKind.SlideTackle, Vector3.back, ball.PossessionRevision);
            Assert.That(ball.CurrentOwner, Is.Null);
            Assert.That(ball.Body.isKinematic, Is.False);

            Assert.That(ball.TryAcquire(owner), Is.True);
            owner.ExecuteRequestedAction(BallActionKind.Shoot, Vector3.forward, ball.PossessionRevision);
            Assert.That(ball.CurrentOwner, Is.Null);
        }
        finally
        {
            Object.DestroyImmediate(matchObject);
        }
    }

    private GameObject ballObject;
    private GameObject playerObject;
    private BallConfig config;
    private BallController ball;
    private PlayerBallHandler owner;

    [SetUp]
    public void SetUp()
    {
        ballObject = new GameObject("Ball");
        ballObject.AddComponent<SphereCollider>();
        ballObject.AddComponent<Rigidbody>();
        ball = ballObject.AddComponent<BallController>();
        InvokePrivateMethod(ball, "Awake");

        playerObject = new GameObject("Player");
        playerObject.AddComponent<CharacterState>();
        owner = playerObject.AddComponent<PlayerBallHandler>();

        config = ScriptableObject.CreateInstance<BallConfig>();
        config.Possession.acquireRange = 2f;
        config.Possession.reacquireDelay = 1f;
    }

    [TearDown]
    public void TearDown()
    {
        Object.DestroyImmediate(config);
        Object.DestroyImmediate(playerObject);
        Object.DestroyImmediate(ballObject);
    }

    [Test]
    public void Release_PreventsReacquisitionUntilConfiguredDelayExpires()
    {
        BallPossessionController possession = new BallPossessionController(owner, ball, config);
        Assert.That(possession.AcquireInitial(true), Is.True);

        Assert.That(possession.Release(10f, Vector3.forward), Is.True);
        Assert.That(possession.TryAcquire(10.5f, true), Is.False);
        Assert.That(possession.TryAcquire(11f, true), Is.True);
    }

    [Test]
    public void ClearIfOwner_ClearsOnlyTheOwningPlayersPossession()
    {
        BallPossessionController possession = new BallPossessionController(owner, ball, config);
        Assert.That(possession.AcquireInitial(true), Is.True);

        possession.ClearIfOwner();

        Assert.That(ball.CurrentOwner, Is.Null);
    }

    private static void InvokePrivateMethod(object target, string methodName)
    {
        target.GetType()
            .GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(target, null);
    }
}
