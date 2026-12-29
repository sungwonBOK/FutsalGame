using UnityEngine;

/// <summary>
/// 다른 플레이어를 화면에 옮기는 규칙. 마지막으로 받은 속도로 계속 움직이면서 받은 위치와의 차이를 서서히 줄인다.
/// 받은 위치를 뒤쫓기만 하면 달리는 상대가 항상 늦게 보인다.
/// </summary>
public static class P2pSnapshotPresentation
{
    /// <summary>이보다 오래 새 정보가 없으면 예측을 멈춘다. 끊긴 상대가 계속 미끄러지지 않게 한다.</summary>
    public const float MaxPredictionSeconds = 0.1f;
    private const float PositionCorrectionSpeed = 12f;
    private const float YawCorrectionSpeed = 20f;

    public static void Step(
        Vector3 currentPosition,
        float currentYawDegrees,
        P2pPlayerSnapshot latest,
        float secondsSinceReceived,
        float deltaTime,
        out Vector3 position,
        out float yawDegrees)
    {
        float age = Mathf.Max(0f, secondsSinceReceived);
        Vector3 predicted = latest.Position + latest.PlanarVelocity * Mathf.Min(age, MaxPredictionSeconds);
        Vector3 moved = age < MaxPredictionSeconds ? currentPosition + latest.PlanarVelocity * deltaTime : currentPosition;
        position = Vector3.Lerp(moved, predicted, Mathf.Clamp01(PositionCorrectionSpeed * deltaTime));
        yawDegrees = Mathf.LerpAngle(currentYawDegrees, latest.YawDegrees, Mathf.Clamp01(YawCorrectionSpeed * deltaTime));
    }
}
