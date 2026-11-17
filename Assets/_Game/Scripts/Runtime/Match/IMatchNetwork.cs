using UnityEngine;

/// <summary>
/// 온라인 경기에서 경기 흐름(시간, 득점, 일시정지, 리셋)을 누가 굴리고 어떻게 알릴지 정한다.
/// <see cref="GameManager"/>에 주입되지 않으면 오프라인으로 동작한다(항상 권한, 로컬 연출).
/// </summary>
public interface IMatchNetwork
{
    /// <summary>이 프로세스가 경기 흐름을 굴려도 되는지(아니면 복제받은 상태를 반영만 한다).</summary>
    bool HasAuthority { get; }

    /// <summary>온라인 경기 중인지. 온라인이면 일시정지가 타임스케일을 건드리지 않는다.</summary>
    bool IsOnline { get; }

    /// <summary>득점 연출을 모두에게 방송했으면 true. true면 로컬에서 따로 재생하지 않는다.</summary>
    bool TryBroadcastGoal(Vector3 goalPosition, bool playerScored);
}

/// <summary>
/// 선수의 이동 권한이 다른 프로세스에 있을 때, 킥오프 리셋을 그 권한자에게 맡기는 컴포넌트.
/// 없거나 false를 돌려주면 <see cref="GameManager"/>가 위치를 직접 되돌린다.
/// </summary>
public interface IKickoffResetRelay
{
    /// <summary>이동 권한자에게 킥오프 리셋을 지시했으면 true. true면 여기서 위치를 옮기지 않는다.</summary>
    bool TryRequestKickoffReset(Vector3 position, Quaternion rotation);
}
