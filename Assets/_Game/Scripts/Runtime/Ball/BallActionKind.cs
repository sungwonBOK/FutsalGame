/// <summary>
/// 선수가 공 권한자에게 요청하는 공 동작. 네트워크로 바이트 값이 오가므로 기존 값의 순서를 바꾸지 않는다.
/// </summary>
public enum BallActionKind : byte
{
    Shoot,
    Pass,
    LobPass,
    StartChargeShot,
    StartChargePass,
    ReleaseChargeShot,
    ReleaseChargePass,
    CancelCharge,
    SprintDribbleOn,
    SprintDribbleBurstOn,
    SprintDribbleOff,
}
