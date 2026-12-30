using UnityEngine;

/// <summary>한 팀의 유니폼 색. 무늬는 모든 팀이 같고 색만 다르다.</summary>
public sealed class TeamKit
{
    public static readonly TeamKit Blue = new TeamKit(new Color32(24, 74, 224, 255), new Color32(12, 22, 66, 255), new Color32(232, 246, 255, 255));
    public static readonly TeamKit Red = new TeamKit(new Color32(214, 26, 38, 255), new Color32(78, 9, 28, 255), new Color32(255, 200, 66, 255));

    /// <summary>바탕, 어깨와 옆구리, 선과 등번호.</summary>
    public readonly Color Primary, Secondary, Accent;

    private TeamKit(Color primary, Color secondary, Color accent)
    {
        Primary = primary;
        Secondary = secondary;
        Accent = accent;
    }
}
