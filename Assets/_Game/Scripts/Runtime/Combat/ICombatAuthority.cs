using UnityEngine;

/// <summary>동작 제출 결과.</summary>
public enum CombatSubmitResult
{
    /// <summary>이 프로세스가 대상 탐색과 피격 판정을 이어서 한다.</summary>
    ResolveHere,
    /// <summary>호스트나 방어자에게 전송했다. 여기서는 판정하지 않는다.</summary>
    HandledElsewhere,
    /// <summary>이 프로세스에서 판정할 수 없고 전송하지도 않았다(예: 직접 P2P 대상 없음, 판정 권한 없음).</summary>
    Rejected,
}

/// <summary>
/// 선수 한 명의 전투 동작을 어디서 판정하고 누가 연출할지 결정하고 실행한다.
/// CombatController는 이 인터페이스만 보고, 오프라인·NGO·직접 P2P의 차이를 모른다.
/// </summary>
public interface ICombatAuthority
{
    /// <summary>
    /// 동작을 제출한다. 경로를 고르고, ResolveHere가 아니면 전송·방송까지 끝낸다.
    /// 동작 연출(모션·먼지)의 로컬 재생도 여기서 결정한다.
    /// </summary>
    /// <param name="lockedDirection">방향 보정이 끝난 동작 방향.</param>
    /// <param name="requestedDirection">입력에서 들어온 원래 방향(호스트 요청에 그대로 보낸다).</param>
    CombatSubmitResult Submit(CombatActionKind kind, Vector3 lockedDirection, Vector3 requestedDirection);

    /// <summary>진행 중인 슬라이딩의 접촉을 이 프로세스가 판정해도 되는지.</summary>
    bool CanResolveHits { get; }

    /// <summary>판정된 피격의 연출을 재생하거나 방송한다.</summary>
    void PublishHit(CharacterState victim, Vector3 hitPosition, Vector3 hitDirection);

    /// <summary>이 프로세스가 판정한 막기를 다른 화면과 막은 선수의 소유자에게 알린다.</summary>
    void PublishBlock(CharacterState victim, Vector3 attackerPosition);

    /// <summary>공격자의 파워 게이지 보상을 지급하거나, 원격 소유자에게 지급을 요청한다.</summary>
    void AwardPower(PowerGaugeGainSource source);

    /// <summary>잡힌 선수가 이 프로세스에서 스스로 빠져나와도 되는지. 직접 P2P 중이면 잡은 쪽이 풀어야 한다.</summary>
    bool AllowsLocalGrabEscape { get; }

    /// <summary>내가 잡기를 취소했음을 알린다(직접 P2P면 상대에게 해제를 보낸다).</summary>
    void NotifyGrabCancelled();
}

/// <summary>권한 구현이 이 클라이언트에서만 재생시키는 전투 효과.</summary>
public interface ICombatLocalEffects
{
    void PlayActionPresentationLocal(CombatActionKind kind);
    void PlayHitPresentationLocal(Vector3 hitPosition, Vector3 hitDirection, bool involvesLocalPlayer);
    void AddPowerLocal(PowerGaugeGainSource source);
}
