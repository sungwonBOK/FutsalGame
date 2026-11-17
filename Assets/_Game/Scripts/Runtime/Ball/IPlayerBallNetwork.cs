using UnityEngine;

/// <summary>
/// 온라인 경기에서 한 선수의 공 동작을 어디서 처리하고 어떻게 알릴지 정한다.
/// <see cref="PlayerBallHandler"/>에 주입되지 않으면 오프라인으로 동작한다(모두 로컬 처리).
/// </summary>
public interface IPlayerBallNetwork
{
    /// <summary>공 동작을 로컬에서 처리하지 않고 공 권한자에게 보내야 하는지.</summary>
    bool ForwardsActions { get; }

    /// <summary>공 권한자에서 원격 선수의 스프린트 드리블 방향을 매 프레임 갱신해야 하는지.</summary>
    bool RefreshesRemoteSprint { get; }

    /// <summary>이 선수가 이 화면의 주인공인지(카메라 흔들림 등 개인 연출).</summary>
    bool IsLocalViewer { get; }

    /// <summary>공 동작을 공 권한자에게 보낸다. 보낼 때의 소유 리비전으로 오래된 요청을 걸러낸다.</summary>
    void SendAction(BallActionKind kind, Vector3 direction, uint possessionRevision);

    /// <summary>확정된 킥 연출을 모두에게 방송했으면 true. true면 로컬에서 따로 재생하지 않는다.</summary>
    bool TryBroadcastKick(Vector3 direction, bool shot);

    /// <summary>원격 선수의 이동 속도를 알면 true(슛에 실을 관성).</summary>
    bool TryGetRemoteVelocity(out Vector3 velocity);
}
