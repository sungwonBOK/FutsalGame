using System;

/// <summary>꾸미기를 시작할 얼굴과 무작위 얼굴을 만든다. 실제 인물을 본뜬 프리셋은 넣지 않는다.</summary>
public static class AppearancePresets
{
    // 피부, 눈색, 머리, 머리색, 눈썹, 수염, 얼굴 모양 시드. 얼굴 모양은 시드로 뽑은 가상의 얼굴이다.
    private static readonly int[][] Starters =
    {
        new[] { 1, 1, 2, 2, 0, 0, 11 },
        new[] { 2, 0, 3, 0, 0, 1, 23 },
        new[] { 0, 4, 4, 5, 0, 2, 37 },
        new[] { 4, 0, 8, 0, 1, 5, 41 },
        new[] { 7, 0, 1, 0, 1, 1, 59 },
        new[] { 8, 0, 10, 0, 0, 6, 67 },
        new[] { 3, 2, 11, 1, 3, 3, 73 },
        new[] { 6, 1, 7, 1, 0, 0, 89 }
    };

    public static int StarterCount => Starters.Length;

    /// <summary>고르는 과정 없이 바로 꾸밀 수 있는 평범한 얼굴.</summary>
    public static CharacterAppearance CreateDefault()
    {
        var appearance = new CharacterAppearance();
        appearance.SetChoice(AppearanceChoice.SkinTone, 2);
        appearance.SetChoice(AppearanceChoice.HairStyle, 2);
        appearance.SetChoice(AppearanceChoice.HairColor, 1);
        appearance.SetChoice(AppearanceChoice.BeardColor, 1);
        return appearance;
    }

    public static CharacterAppearance CreateStarter(int index)
    {
        int[] starter = Starters[index];
        var appearance = new CharacterAppearance();
        ShapeFace(appearance, new Random(starter[6]), 1.1f);
        ApplyBody(appearance, 0);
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
        for (int i = 0; i < (int)AppearanceChoice.Count; i++)
            appearance.SetChoice((AppearanceChoice)i, random.Next(AppearanceOptions.CountOf((AppearanceChoice)i)));
        appearance.SetChoice(AppearanceChoice.BeardColor, appearance.GetChoice(AppearanceChoice.HairColor));
        return appearance;
    }

    public static readonly string[] BodyNames = { "기본", "마른 체형", "큰 키", "작은 키", "다부진", "근육질" };

    // 키, 체격, 어깨, 목, 머리 크기, 가슴, 허리, 팔, 다리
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
        AppearanceSlider.WaistSize, AppearanceSlider.ArmThickness, AppearanceSlider.LegThickness
    };

    /// <summary>얼굴과 색은 그대로 두고 체형만 바꾼다.</summary>
    public static void ApplyBody(CharacterAppearance appearance, int index)
    {
        for (int i = 0; i < BodySliders.Length; i++)
            appearance.SetSlider(BodySliders[i], Bodies[index][i]);
    }

    /// <summary>체형은 그대로 두고 시작 얼굴만 바꾼다.</summary>
    public static CharacterAppearance WithBodyOf(CharacterAppearance face, CharacterAppearance body)
    {
        foreach (AppearanceSlider slider in BodySliders)
            face.SetSlider(slider, body.GetSlider(slider));
        face.SetChoice(AppearanceChoice.BootColor, body.GetChoice(AppearanceChoice.BootColor));
        return face;
    }

    /// <summary>두 난수를 평균 내 극단적인 값이 드물게 나오게 한다.</summary>
    private static void ShapeFace(CharacterAppearance appearance, Random random, float strength)
    {
        for (int i = 0; i <= (int)AppearanceSlider.LegThickness; i++)
            appearance.SetSlider((AppearanceSlider)i,
                (float)(random.NextDouble() + random.NextDouble() - 1.0) * strength);
    }
}
