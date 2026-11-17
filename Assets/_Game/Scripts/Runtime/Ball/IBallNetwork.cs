using UnityEngine;

/// <summary>
/// 온라인 경기에서 공 상태를 바꿀 권한과 소유자 복제를 맡는다.
/// <see cref="BallController"/>에 주입되지 않으면 오프라인으로 동작한다(항상 권한, 복제 없음).
/// </summary>
public interface IBallNetwork
{
    /// <summary>이 프로세스가 공 상태(소유, 물리, 위치)를 바꿔도 되는지.</summary>
    bool HasAuthority { get; }

    /// <summary>바뀐 소유자와 리비전을 다른 참가자에게 알린다.</summary>
    void PublishOwner(BallController ball);

    /// <summary>보간 없이 다른 참가자 화면의 공도 즉시 옮긴다(킥오프 리셋).</summary>
    void Teleport(Vector3 position, Quaternion rotation);
}
