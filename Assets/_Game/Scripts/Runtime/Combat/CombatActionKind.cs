/// <summary>
/// 선수가 시작하는 전투 동작의 종류.
/// NGO RPC로 그대로 직렬화되므로 기존 값의 순서와 byte 값을 바꾸지 않는다.
/// </summary>
public enum CombatActionKind : byte
{
    Punch,
    SlideTackle,
    CrossPunch,
    PowerStun,
}
