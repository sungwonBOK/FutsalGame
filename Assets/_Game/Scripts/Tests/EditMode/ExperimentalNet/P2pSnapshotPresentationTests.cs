using NUnit.Framework;
using UnityEngine;

public class P2pSnapshotPresentationTests
{
    private const float StepSeconds = 0.02f;

    [Test]
    public void AStandingPlayerIsMovedTowardTheReceivedPositionAndYaw()
    {
        P2pPlayerSnapshot latest = new P2pPlayerSnapshot(1, new Vector3(10f, 0f, 0f), 90f);

        P2pSnapshotPresentation.Step(Vector3.zero, 0f, latest, 0f, StepSeconds, out Vector3 position, out float yawDegrees);

        Assert.That(position.x, Is.EqualTo(2.4f).Within(0.001f));
        Assert.That(yawDegrees, Is.EqualTo(36f).Within(0.01f));
    }

    [Test]
    public void ARunningPlayerIsShownWithoutExtraDelay()
    {
        const float speed = 6f;
        float shown = 0f;
        for (int i = 1; i <= 100; i++)
        {
            float now = i * StepSeconds;
            float receivedAt = Mathf.Floor(now / 0.04f) * 0.04f;
            P2pPlayerSnapshot latest = new P2pPlayerSnapshot(
                1, new Vector3(speed * receivedAt, 0f, 0f), 0f, new Vector3(speed, 0f, 0f));
            P2pSnapshotPresentation.Step(new Vector3(shown, 0f, 0f), 0f, latest, now - receivedAt, StepSeconds,
                out Vector3 position, out _);
            shown = position.x;
        }

        Assert.That(shown, Is.EqualTo(speed * 100 * StepSeconds).Within(0.05f));
    }

    [Test]
    public void PredictionStopsWhenNothingArrives()
    {
        P2pPlayerSnapshot latest = new P2pPlayerSnapshot(1, Vector3.zero, 0f, new Vector3(6f, 0f, 0f));
        Vector3 position = Vector3.zero;
        for (int i = 1; i <= 200; i++)
            P2pSnapshotPresentation.Step(position, 0f, latest, i * StepSeconds, StepSeconds, out position, out _);

        Assert.That(position.x, Is.EqualTo(6f * P2pSnapshotPresentation.MaxPredictionSeconds).Within(0.01f));
    }
}
