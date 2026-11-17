/// <summary>경기 리셋의 범위.</summary>
public enum MatchResetScope
{
    /// <summary>킥오프·득점·경기 종료 때 선수를 시작 위치로 되돌리면서 함께 지우는 상태(기절, 스태미나, 쿨다운, 입력 등).</summary>
    Kickoff,

    /// <summary>새 경기를 시작할 때만 지우는 상태(파워 게이지 등).</summary>
    NewMatch,
}

/// <summary>
/// 경기 리셋 때 자기 상태를 스스로 되돌리는 컴포넌트.
/// <see cref="MatchReset.Apply"/>가 선수 오브젝트의 모든 구현을 부르므로,
/// 상태를 가진 시스템을 새로 만들 때 <see cref="GameManager"/>를 고칠 필요가 없다.
/// 리셋은 여러 번 불려도 같은 결과여야 한다(온라인에서는 호스트와 소유자 양쪽에서 불린다).
/// </summary>
public interface IMatchResettable
{
    void ResetForMatch(MatchResetScope scope);
}
