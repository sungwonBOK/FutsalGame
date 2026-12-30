/// <summary>창고 경기장의 치수(m). 골대와 충돌체는 씬에 이미 있는 값과 같아야 한다.</summary>
public static class WarehouseArenaLayout
{
    public const float GoalLine = 30f;
    public const float TouchLine = 17.4f;
    public const float GoalHalfWidth = 4.5f;
    public const float PenaltyRadius = 7.5f;
    public const float CenterRadius = 5.5f;
    public const float LineWidth = 0.12f;

    /// <summary>벽 충돌체의 안쪽 면은 X=±35.5, Z=±17.5다. 보이는 펜스는 그 안쪽 면에 맞춘다.</summary>
    public const float FenceX = 35.5f;
    public const float FenceZ = 17.5f;

    /// <summary>광고판 높이. 벽 충돌체 높이(2m)와 같다. 유리 펜스와 관중석은 이 위에서 시작한다.</summary>
    public const float BoardHeight = 2f;
    public const float GlassTop = 4f;
    public const float FirstSeatRow = 1.5f;

    public const float HallX = 43.45f;
    public const float HallZ = 25.25f;
    public const float ApronY = -0.26f;
    public const float EaveY = 9.75f;
    public const float RidgeY = 11.25f;

    public static readonly float[] ColumnX = { -38f, -26f, -13f, 0f, 13f, 26f, 38f };
    public static readonly float[] TrussX = { -38f, -25.4f, -12.7f, 0f, 12.7f, 25.4f, 38f };
}
