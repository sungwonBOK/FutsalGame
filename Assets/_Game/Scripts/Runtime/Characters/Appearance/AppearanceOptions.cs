using System;
using UnityEngine;

/// <summary>고를 수 있는 색과 스타일 목록. 저장 값은 순서(인덱스)이므로 새 항목은 맨 뒤에만 추가한다.</summary>
public static class AppearanceOptions
{
    public static readonly Color[] SkinTones =
    {
        Rgb(0xF3D3BD), Rgb(0xE8BE9F), Rgb(0xDDAA84), Rgb(0xCB9268), Rgb(0xB57A50), Rgb(0x9A6240),
        Rgb(0x7F4D31), Rgb(0x673C27), Rgb(0x50301F), Rgb(0x3B2318)
    };

    public static readonly Color[] HairColors =
    {
        Rgb(0x14110F), Rgb(0x2B1D15), Rgb(0x4A2F1E), Rgb(0x6E4526), Rgb(0x9A6A38), Rgb(0xC99B57), Rgb(0xE8CF96),
        Rgb(0x8C3518), Rgb(0x8A8782), Rgb(0xE4E1DA), Rgb(0xC92F4A), Rgb(0x2C62C4), Rgb(0x2E9C6A), Rgb(0xD978B4)
    };

    public static readonly Color[] EyeColors =
    {
        Rgb(0x4A2C17), Rgb(0x7A4B22), Rgb(0x9C7A36), Rgb(0x5E7F42), Rgb(0x4E86B8), Rgb(0x8AA3B3), Rgb(0x2A1A10)
    };

    public static readonly Color[] BootColors =
    {
        Rgb(0x2A2C30), Rgb(0xF2F2F0), Rgb(0xE3342F), Rgb(0xFF8A1F), Rgb(0xF4E03A), Rgb(0x35D07F), Rgb(0x2B7BE4), Rgb(0xE64FA8)
    };

    public static readonly string[] HairStyles =
    {
        "민머리", "반삭", "짧은 머리", "가르마", "올림 머리", "뒤로 넘김", "모히칸", "아프로", "곱슬 윗머리",
        "콘로우", "드레드", "묶은 머리", "긴 머리", "크롭", "소프트 모히칸", "내린 앞머리", "커튼 머리", "웨이브",
        "멀릿", "중간 곱슬", "하이탑", "트위스트", "땋은 머리", "포니테일", "탑노트"
    };

    public static readonly string[] BrowStyles = { "자연스럽게", "두껍게", "얇게", "일자" };

    public static readonly string[] BeardStyles =
    {
        "없음", "까칠한 수염", "짧은 수염", "풍성한 수염", "콧수염", "턱수염", "콧수염+턱"
    };

    public static int CountOf(AppearanceChoice choice) => choice switch
    {
        AppearanceChoice.SkinTone => SkinTones.Length,
        AppearanceChoice.EyeColor => EyeColors.Length,
        AppearanceChoice.HairStyle => HairStyles.Length,
        AppearanceChoice.HairColor => HairColors.Length,
        AppearanceChoice.BrowStyle => BrowStyles.Length,
        AppearanceChoice.BeardStyle => BeardStyles.Length,
        AppearanceChoice.BeardColor => HairColors.Length,
        AppearanceChoice.BootColor => BootColors.Length,
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    private static Color Rgb(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
}
