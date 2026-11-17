using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class KickoffResetterTests
{
    private static readonly Vector3 BallStart = new Vector3(0f, 0.5f, 0f);

    private readonly List<GameObject> created = new List<GameObject>();
    private Rigidbody ball;
    private KickoffResetter resetter;

    [SetUp]
    public void SetUp()
    {
        GameObject ballObject = Track(new GameObject("ResetterBall"));
        ballObject.transform.position = BallStart;
        ballObject.AddComponent<SphereCollider>();
        ball = ballObject.AddComponent<Rigidbody>();
        resetter = new KickoffResetter(ball);
        resetter.CaptureBallStart();
    }

    [TearDown]
    public void TearDown()
    {
        foreach (GameObject go in created)
            if (go != null) Object.DestroyImmediate(go);
        created.Clear();
    }

    [Test]
    public void RegisteringTheSameCharacterTwiceKeepsOneEntry()
    {
        Transform character = Track(new GameObject("Character")).transform;

        resetter.Register(character, Vector3.zero, Quaternion.identity);
        resetter.Register(character, Vector3.one, Quaternion.identity);

        Assert.That(resetter.RegisteredCount, Is.EqualTo(1));
    }

    [Test]
    public void ResetCharactersMovesEachToItsStartAndDropsDestroyedOnes()
    {
        Transform alive = Track(new GameObject("Alive")).transform;
        Transform gone = Track(new GameObject("Gone")).transform;
        Vector3 start = new Vector3(4f, 0f, -2f);
        resetter.Register(alive, start, Quaternion.identity);
        resetter.Register(gone, Vector3.zero, Quaternion.identity);
        alive.position = new Vector3(9f, 0f, 9f);
        Object.DestroyImmediate(gone.gameObject);

        resetter.ResetCharacters();

        Assert.That(alive.position, Is.EqualTo(start));
        Assert.That(resetter.RegisteredCount, Is.EqualTo(1));
    }

    [Test]
    public void UnregisterRemovesTheCharacter()
    {
        Transform character = Track(new GameObject("Character")).transform;
        resetter.Register(character, Vector3.zero, Quaternion.identity);

        resetter.Unregister(character);

        Assert.That(resetter.RegisteredCount, Is.EqualTo(0));
    }

    [Test]
    public void ResetBallReturnsAPlainBallToItsStartAndStopsIt()
    {
        ball.position = ball.transform.position = new Vector3(5f, 3f, 5f);
        ball.linearVelocity = Vector3.forward * 10f;

        resetter.ResetBall();

        Assert.That(ball.transform.position, Is.EqualTo(BallStart));
        Assert.That(ball.linearVelocity, Is.EqualTo(Vector3.zero));
    }

    [Test]
    public void ResetBallUsesTheBallControllerWhenThereIsOne()
    {
        BallController controller = ball.gameObject.AddComponent<BallController>();
        typeof(BallController).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, null);
        resetter = new KickoffResetter(ball);
        resetter.CaptureBallStart();
        ball.transform.position = new Vector3(5f, 3f, 5f);

        resetter.ResetBall();

        Assert.That(ball.transform.position, Is.EqualTo(BallStart));
    }

    [Test]
    public void ABallOutsideTheHeightLimitsIsReturnedToTheStart()
    {
        ball.position = ball.transform.position = new Vector3(1f, -10f, 1f);

        resetter.EnforceBallHeightLimits(minHeight: -3f, maxHeight: 25f);

        Assert.That(ball.transform.position, Is.EqualTo(BallStart));
    }

    [Test]
    public void ABallInsideTheHeightLimitsIsLeftAlone()
    {
        Vector3 inPlay = new Vector3(1f, 2f, 1f);
        ball.position = ball.transform.position = inPlay;

        resetter.EnforceBallHeightLimits(minHeight: -3f, maxHeight: 25f);

        Assert.That(ball.transform.position, Is.EqualTo(inPlay));
    }

    [Test]
    public void WithoutABall_BallResetsDoNothing()
    {
        KickoffResetter noBall = new KickoffResetter(null);
        noBall.CaptureBallStart();

        Assert.DoesNotThrow(() =>
        {
            noBall.ResetBall();
            noBall.EnforceBallHeightLimits(-3f, 25f);
        });
    }

    private GameObject Track(GameObject go)
    {
        created.Add(go);
        return go;
    }
}
