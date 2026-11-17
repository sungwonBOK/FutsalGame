/// <summary>
/// 선수가 시작하는 전투 동작의 종류.
/// NGO RPC와 직접 P2P 패킷이 이 byte 값을 그대로 보낸다.
/// 새 동작은 맨 뒤에만 추가하고, 기존 값의 순서와 숫자를 바꾸거나 지우지 않는다.
/// </summary>
public enum CombatActionKind : byte
{
    Punch = 0,
    SlideTackle = 1,
    CrossPunch = 2,
    PowerStun = 3,
    Grab = 4,
}
