using System;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 한 선수의 공 동작을 주입된 <see cref="IPlayerBallNetwork"/>로 중계한다.
///  - 보내는 쪽: 차지·스프린트 같은 입력을 공 권한자가 알아듣는 동작 종류로 바꿔 보낸다.
///    스프린트는 매 프레임 보내면 낭비라, 눌림/폭발 상태가 바뀔 때만 보낸다.
///  - 받는 쪽(공 권한자): 원격 선수가 스프린트를 누르고 있는지 기억한다.
///  - 네트워크 호출이 예외를 던지면 로그만 남기고 "처리되지 않음"으로 돌려준다(공 로직은 계속 돈다).
/// 네트워크가 없으면 모두 로컬 처리로 본다.
/// </summary>
public sealed class PlayerBallNetworkRelay
{
    private readonly Object logContext;
    private IPlayerBallNetwork network;
    private bool lastSentSprintHeld;
    private bool lastSentBurstSprint;

    public PlayerBallNetworkRelay(Object logContext)
    {
        this.logContext = logContext;
    }

    /// <summary>공 권한자에서 본 원격 선수의 스프린트 눌림 상태.</summary>
    public bool RemoteSprintHeld { get; private set; }
    public bool RemoteBurstSprint { get; private set; }

    /// <summary>공 동작을 로컬에서 처리하지 않고 공 권한자에게 보내야 하는지.</summary>
    public bool ForwardsActions => network != null && network.ForwardsActions;

    /// <summary>공 권한자에서 원격 선수의 스프린트 방향을 매 프레임 갱신해야 하는지.</summary>
    public bool RefreshesRemoteSprint => network != null && network.RefreshesRemoteSprint;

    /// <summary>이 화면의 주인공인지(카메라 흔들림). 오프라인이면 true.</summary>
    public bool IsLocalViewer => network == null || network.IsLocalViewer;

    public void SetNetwork(IPlayerBallNetwork value) => network = value;

    public static bool IsSprintInput(BallActionKind kind) =>
        kind == BallActionKind.SprintDribbleOn
        || kind == BallActionKind.SprintDribbleBurstOn
        || kind == BallActionKind.SprintDribbleOff;

    public void Send(BallActionKind kind, Vector3 direction, uint possessionRevision)
    {
        if (network == null)
            return;
        try
        {
            network.SendAction(kind, direction, possessionRevision);
        }
        catch (Exception error)
        {
            // 전송 실패는 이 입력 하나만 잃는다. 공 상태는 권한자가 정하므로 로컬에서 바꾸지 않는다.
            Debug.LogException(error, logContext);
        }
    }

    public void SendChargeStart(BallChargeAction action, Vector3 direction, uint possessionRevision) =>
        Send(action == BallChargeAction.Pass ? BallActionKind.StartChargePass : BallActionKind.StartChargeShot,
            direction, possessionRevision);

    public void SendChargeRelease(BallChargeAction action, Vector3 direction, uint possessionRevision) =>
        Send(action == BallChargeAction.Pass ? BallActionKind.ReleaseChargePass : BallActionKind.ReleaseChargeShot,
            direction, possessionRevision);

    /// <summary>스프린트 눌림/폭발 상태가 지난번에 보낸 것과 다를 때만 보낸다. 방향은 권한자가 복제된 캐릭터 방향을 쓴다.</summary>
    public void SendSprintIfChanged(bool held, bool burstSprint, Vector3 direction, uint possessionRevision)
    {
        if (held == lastSentSprintHeld && burstSprint == lastSentBurstSprint)
            return;

        lastSentSprintHeld = held;
        lastSentBurstSprint = burstSprint;
        BallActionKind kind = !held
            ? BallActionKind.SprintDribbleOff
            : burstSprint ? BallActionKind.SprintDribbleBurstOn : BallActionKind.SprintDribbleOn;
        Send(kind, direction, possessionRevision);
    }

    /// <summary>공 권한자: 원격 선수가 보낸 스프린트 요청을 기억한다.</summary>
    public void RecordRemoteSprint(BallActionKind kind)
    {
        RemoteSprintHeld = kind == BallActionKind.SprintDribbleOn || kind == BallActionKind.SprintDribbleBurstOn;
        RemoteBurstSprint = kind == BallActionKind.SprintDribbleBurstOn;
    }

    /// <summary>보낸·받은 입력 기억을 지운다(킥오프 리셋, 비활성화).</summary>
    public void ClearInputMemory()
    {
        lastSentSprintHeld = lastSentBurstSprint = false;
        RemoteSprintHeld = RemoteBurstSprint = false;
    }

    /// <summary>확정된 킥 연출을 모두에게 방송했으면 true. 실패하면 false라서 호출자가 로컬로 보여준다.</summary>
    public bool TryBroadcastKick(Vector3 direction, bool shot)
    {
        if (network == null)
            return false;
        try
        {
            return network.TryBroadcastKick(direction, shot);
        }
        catch (Exception error)
        {
            Debug.LogException(error, logContext);
            return false;
        }
    }

    /// <summary>원격 선수의 이동 속도를 알면 true(슛에 실을 관성). 실패해도 슛은 나간다.</summary>
    public bool TryGetRemoteVelocity(out Vector3 velocity)
    {
        velocity = default;
        if (network == null)
            return false;
        try
        {
            return network.TryGetRemoteVelocity(out velocity);
        }
        catch (Exception error)
        {
            Debug.LogException(error, logContext);
            velocity = default;
            return false;
        }
    }
}
