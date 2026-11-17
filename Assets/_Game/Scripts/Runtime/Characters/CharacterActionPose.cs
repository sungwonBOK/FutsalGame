/// <summary>
/// 다른 컴퓨터에서 온 동작처럼, 로컬 판정 없이 모션만 재생할 때 쓰는 캐릭터 동작 포즈.
/// 네트워크 메시지 타입과 분리되어 있어 애니메이터가 전송 방식을 알 필요가 없다.
/// </summary>
public enum CharacterActionPose : byte
{
    Punch = 0,
    CrossPunch = 1,
    Tackle = 2,
    Grab = 3,
    Block = 4,
}
