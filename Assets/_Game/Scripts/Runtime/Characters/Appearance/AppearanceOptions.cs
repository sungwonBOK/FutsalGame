using System;
using UnityEngine;

/// <summary>고를 수 있는 색과 스타일 목록. 저장 값은 순서(인덱스)이므로 새 항목은 맨 뒤에만 추가한다.</summary>
public static class AppearanceOptions
{
    public static readonly Color[] SkinTones =
    {
        Rgb(0xF3D3BD), Rgb(0xE8BE9F), Rgb(0xDDAA84), Rgb(0xCB9268), Rgb(0xB57A50), Rgb(0x9A6240),
        Rgb(0x7F4D31), Rgb(0x673C27), Rgb(0x50301F), Rgb(0x3B2318),
        Rgb(0xF6DCCB), Rgb(0xEFC8A6), Rgb(0xE0B48F), Rgb(0xC48A5C), Rgb(0xA8714A), Rgb(0x8C5839)
    };

    public static readonly Color[] HairColors =
    {
        Rgb(0x14110F), Rgb(0x2B1D15), Rgb(0x4A2F1E), Rgb(0x6E4526), Rgb(0x9A6A38), Rgb(0xC99B57), Rgb(0xE8CF96),
        Rgb(0x8C3518), Rgb(0x8A8782), Rgb(0xE4E1DA), Rgb(0xC92F4A), Rgb(0x2C62C4), Rgb(0x2E9C6A), Rgb(0xD978B4),
        Rgb(0x1E1A1C), Rgb(0x3A2418), Rgb(0x5B3A24), Rgb(0x845632), Rgb(0xB48549), Rgb(0xD9B878), Rgb(0xF1E3BE), Rgb(0xB5522A),
        Rgb(0x5E5A56), Rgb(0xB9B5AE), Rgb(0x7A2A8C), Rgb(0xF0EDE6)
    };

    public static readonly Color[] EyeColors =
    {
        Rgb(0x4A2C17), Rgb(0x7A4B22), Rgb(0x9C7A36), Rgb(0x5E7F42), Rgb(0x4E86B8), Rgb(0x8AA3B3), Rgb(0x2A1A10),
        Rgb(0x5C3A1E), Rgb(0x6E6A3C), Rgb(0x3E6E8E), Rgb(0x6C7A86)
    };

    public static readonly Color[] BootColors =
    {
        Rgb(0x2A2C30), Rgb(0xF2F2F0), Rgb(0xE3342F), Rgb(0xFF8A1F), Rgb(0xF4E03A), Rgb(0x35D07F), Rgb(0x2B7BE4), Rgb(0xE64FA8)
    };

    public static readonly string[] BrowStyles = { "자연스럽게", "두껍게", "얇게", "일자", "각진", "둥근", "짧은", "처진" };

    /// <summary>얼굴을 만들기 시작하는 바탕. 0은 셋의 가운데다.</summary>
    public static readonly string[] FaceBases = { "기본", "동아시아", "유럽", "아프리카" };
    public static readonly string[] FaceShapes = { "그대로", "계란형", "둥근형", "각진형", "긴 네모형", "삼각형", "역삼각형", "마름모형" };
    public static readonly string[] BodyTypes = { "일반", "근육질" };
    public static readonly string[] Sexes = { "남", "여" };

    public static int CountOf(AppearanceChoice choice) => choice switch
    {
        AppearanceChoice.SkinTone => SkinTones.Length,
        AppearanceChoice.EyeColor => EyeColors.Length,
        AppearanceChoice.HairStyle => HairStyles.All.Length,
        AppearanceChoice.HairColor => HairColors.Length,
        AppearanceChoice.BrowStyle => BrowStyles.Length,
        AppearanceChoice.BeardStyle => BeardStyles.All.Length,
        AppearanceChoice.BeardColor => HairColors.Length,
        AppearanceChoice.BootColor => BootColors.Length,
        AppearanceChoice.FaceBase => FaceBases.Length,
        AppearanceChoice.FaceShape => FaceShapes.Length,
        AppearanceChoice.BodyType => BodyTypes.Length,
        AppearanceChoice.Sex => Sexes.Length,
        _ => throw new ArgumentOutOfRangeException(nameof(choice))
    };

    private static Color Rgb(int hex) => new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
}
