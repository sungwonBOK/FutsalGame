using UnityEngine;

/// <summary>
/// 온라인 경기에서 <see cref="CharacterState"/>가 다른 프로세스와 나눠 갖는 권한.
/// 주입되지 않으면 오프라인으로 동작한다(기절 직접 관리, 넉백 로컬 적용, 보고 없음).
/// </summary>
public interface ICharacterStateNetwork
{
    /// <summary>기절 시간을 이 프로세스가 직접 관리해도 되는지(아니면 복제받은 값을 따른다).</summary>
    bool HasStunAuthority { get; }

    /// <summary>넉백을 이동 권한자에게 보냈으면 true. true면 호출자는 로컬로 밀지 않는다.</summary>
    bool TryRouteKnockback(Vector3 impulse);

    /// <summary>이 프로세스에서 시작한 회피 무적을 판정 권한자에게 알린다.</summary>
    void ReportInvulnerability(float duration);
}
