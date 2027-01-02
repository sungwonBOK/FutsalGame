using System;
using Mathf = UnityEngine.Mathf;

/// <summary>꾸미기를 시작할 얼굴과 무작위 얼굴을 만든다. 실제 인물을 본뜬 프리셋은 넣지 않는다.</summary>
public static class AppearancePresets
{
    // 피부, 눈색, 머리, 머리색, 눈썹, 수염, 얼굴 모양 시드, 부드러운 얼굴이면 1. 얼굴 모양은 시드로 뽑은 가상의 얼굴이다.
    private static readonly int[][] Starters =
    {
        new[] { 1, 1, 2, 2, 0, 0, 11, 0 },
        new[] { 2, 0, 3, 0, 0, 1, 23, 0 },
        new[] { 12, 4, 27, 18, 0, 2, 37, 0 },
        new[] { 4, 0, 8, 0, 1, 5, 41, 0 },
        new[] { 7, 0, 1, 0, 1, 1, 59, 0 },
        new[] { 8, 0, 10, 0, 0, 8, 67, 0 },
        new[] { 3, 2, 11, 1, 3, 3, 73, 0 },
        new[] { 6, 1, 7, 1, 0, 0, 89, 0 },
        new[] { 11, 0, 12, 0, 2, 0, 101, 1 },
        new[] { 12, 9, 37, 18, 2, 0, 103, 1 },
        new[] { 3, 7, 36, 16, 2, 0, 107, 1 },
        new[] { 7, 0, 38, 0, 2, 0, 109, 1 },
        new[] { 11, 0, 35, 14, 2, 0, 113, 1 },
        new[] { 8, 0, 42, 0, 2, 0, 127, 1 },
        new[] { 12, 4, 23, 19, 2, 0, 131, 1 },
        new[] { 14, 0, 16, 15, 2, 0, 137, 1 },
        new[] { 13, 7, 31, 14, 3, 0, 139, 0 },
        new[] { 12, 10, 17, 17, 0, 9, 149, 0 },
        new[] { 9, 0, 39, 0, 1, 2, 151, 0 },
        new[] { 2, 4, 47, 23, 0, 9, 157, 0 },
        new[] { 4, 1, 45, 22, 1, 10, 163, 0 },
        new[] { 12, 9, 46, 17, 0, 7, 167, 0 },
        new[] { 5, 0, 20, 0, 1, 2, 173, 0 },
        new[] { 13, 3, 18, 18, 0, 12, 179, 0 }
    };

    private static readonly int[] NaturalHair = { 0, 1, 2, 3, 4, 5, 14, 15, 16, 17, 18, 19, 21 };

    private const int FirstFemaleStarter = 8, FemaleStarters = 3;

    public static int StarterCount => Starters.Length;

    /// <summary>고르는 과정 없이 바로 꾸밀 수 있는 평범한 얼굴.</summary>
    public static CharacterAppearance CreateDefault()
    {
        var appearance = new CharacterAppearance();
        appearance.SetChoice(AppearanceChoice.SkinTone, 2);
        appearance.SetChoice(AppearanceChoice.EyeColor, 1);
        appearance.SetChoice(AppearanceChoice.HairStyle, 27);
        appearance.SetChoice(AppearanceChoice.HairColor, 1);
        appearance.SetChoice(AppearanceChoice.BeardColor, 1);
        return appearance;
    }

    public static CharacterAppearance CreateStarter(int index)
    {
        int[] starter = Starters[index];
        var appearance = new CharacterAppearance();
        ShapeFace(appearance, new Random(starter[6]), .8f);
        if (starter[7] == 1)
            Soften(appearance);
        ApplyBody(appearance, starter[7]);
        // 부드러운 얼굴 가운데 앞의 몇은 여성 체형으로 보여준다.
        if (index >= FirstFemaleStarter && index < FirstFemaleStarter + FemaleStarters)
            appearance.SetChoice(AppearanceChoice.Sex, 1);
        appearance.SetChoice(AppearanceChoice.SkinTone, starter[0]);
        appearance.SetChoice(AppearanceChoice.EyeColor, starter[1]);
        appearance.SetChoice(AppearanceChoice.HairStyle, starter[2]);
        appearance.SetChoice(AppearanceChoice.HairColor, starter[3]);
        appearance.SetChoice(AppearanceChoice.BrowStyle, starter[4]);
        appearance.SetChoice(AppearanceChoice.BeardStyle, starter[5]);
        appearance.SetChoice(AppearanceChoice.BeardColor, starter[3]);
        return appearance;
    }

    public static CharacterAppearance CreateRandom(Random random)
    {
        var appearance = new CharacterAppearance();
        ShapeFace(appearance, random, 1f);
        if (random.Next(3) == 0)
            Soften(appearance);
        for (int i = 0; i <= (int)AppearanceChoice.BootColor; i++)
            appearance.SetChoice((AppearanceChoice)i, random.Next(AppearanceOptions.CountOf((AppearanceChoice)i)));
        appearance.SetChoice(AppearanceChoice.BodyType, random.Next(3) == 0 ? 1 : 0);
        if (random.Next(2) == 0)
            appearance.SetChoice(AppearanceChoice.BeardStyle, 0);
        if (random.Next(8) != 0) // 염색한 머리는 가끔만 나온다
            appearance.SetChoice(AppearanceChoice.HairColor, NaturalHair[random.Next(NaturalHair.Length)]);
        appearance.SetChoice(AppearanceChoice.BeardColor, appearance.GetChoice(AppearanceChoice.HairColor));
        return appearance;
    }

    public static readonly string[] BodyNames = { "기본", "마른 체형", "큰 키", "작은 키", "다부진", "근육질" };

    // 키, 체격, 어깨, 목, 머리 크기, 가슴, 허리, 팔, 다리. 적지 않은 나머지는 0이다.
    private static readonly float[][] Bodies =
    {
        new[] { 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f },
        new[] { .1f, -.7f, -.5f, -.8f, 0f, -.7f, -.6f, -1f, -.8f },
        new[] { 1f, -.3f, .1f, -.3f, -.4f, -.2f, -.3f, -.5f, -.4f },
        new[] { -1f, .1f, 0f, 0f, .3f, 0f, .1f, -.1f, .4f },
        new[] { -.4f, .6f, .3f, .6f, .2f, .5f, 1f, .5f, .8f },
        new[] { .7f, .7f, 1f, .9f, -.2f, 1f, .2f, 1f, .7f }
    };

    private static readonly AppearanceSlider[] BodySliders =
    {
        AppearanceSlider.BodyHeight, AppearanceSlider.BodyBuild, AppearanceSlider.ShoulderWidth,
        AppearanceSlider.NeckThickness, AppearanceSlider.HeadSize, AppearanceSlider.ChestSize,
        AppearanceSlider.WaistSize, AppearanceSlider.ArmThickness, AppearanceSlider.LegThickness,
        AppearanceSlider.HipSize, AppearanceSlider.CalfSize, AppearanceSlider.ForearmSize, AppearanceSlider.HandSize
    };

    /// <summary>얼굴과 색은 그대로 두고 체형만 바꾼다.</summary>
    public static void ApplyBody(CharacterAppearance appearance, int index)
    {
        for (int i = 0; i < BodySliders.Length; i++)
            appearance.SetSlider(BodySliders[i], i < Bodies[index].Length ? Bodies[index][i] : 0f);
    }

    /// <summary>체형은 그대로 두고 시작 얼굴만 바꾼다.</summary>
    public static CharacterAppearance WithBodyOf(CharacterAppearance face, CharacterAppearance body)
    {
        foreach (AppearanceSlider slider in BodySliders)
            face.SetSlider(slider, body.GetSlider(slider));
        face.SetChoice(AppearanceChoice.BootColor, body.GetChoice(AppearanceChoice.BootColor));
        return face;
    }

    /// <summary>눈썹뼈와 턱이 덜 두드러지고 눈과 입술이 도드라진 얼굴로 옮긴다.</summary>
    private static void Soften(CharacterAppearance appearance)
    {
        foreach ((AppearanceSlider slider, float amount) in new[]
        {
            (AppearanceSlider.JawWidth, -.75f), (AppearanceSlider.JawHeight, -.5f), (AppearanceSlider.ChinWidth, -.6f), (AppearanceSlider.ChinLength, -.2f),
            (AppearanceSlider.BrowDepth, -.9f), (AppearanceSlider.BrowHeight, .45f), (AppearanceSlider.EyeSize, .55f), (AppearanceSlider.EyeOpen, .35f),
            (AppearanceSlider.NoseWidth, -.65f), (AppearanceSlider.NostrilSize, -.5f), (AppearanceSlider.NoseLength, -.3f), (AppearanceSlider.NeckThickness, -.8f)
        })
            appearance.SetSlider(slider, Mathf.Clamp(appearance.GetSlider(slider) * .4f + amount, -1f, 1f));
        appearance.SetSlider(AppearanceSlider.LipColor, .35f);
        appearance.SetSlider(AppearanceSlider.Blush, .15f);
    }

    /// <summary>조절값의 끝은 드문 얼굴이므로, 무작위 얼굴은 그 일부만 쓴다.</summary>
    private const float FaceSpread = .5f, DetailSpread = .35f, BodySpread = .6f;

    /// <summary>바탕 얼굴과 얼굴형을 고르고, 두 난수를 평균 내 극단적인 값이 드물게 나오게 조절값을 뽑는다.</summary>
    private static void ShapeFace(CharacterAppearance appearance, Random random, float strength)
    {
        appearance.SetChoice(AppearanceChoice.FaceBase, random.Next(AppearanceOptions.FaceBases.Length));
        appearance.SetChoice(AppearanceChoice.FaceShape, random.Next(AppearanceOptions.FaceShapes.Length));
        Spread(AppearanceSlider.HeadWidth, AppearanceSlider.EarAngle, FaceSpread);
        Spread(AppearanceSlider.BodyHeight, AppearanceSlider.LegThickness, BodySpread);
        Spread(AppearanceSlider.EyeInnerCorner, AppearanceSlider.EarLobe, DetailSpread);

        void Spread(AppearanceSlider first, AppearanceSlider last, float spread)
        {
            for (int i = (int)first; i <= (int)last; i++)
                appearance.SetSlider((AppearanceSlider)i, (float)(random.NextDouble() + random.NextDouble() - 1.0) * strength * spread);
        }
    }
}
