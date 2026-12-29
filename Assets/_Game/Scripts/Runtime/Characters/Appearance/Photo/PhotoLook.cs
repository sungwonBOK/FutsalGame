using System;
using UnityEngine;

/// <summary>사진에서 보이는 피부색, 눈동자색, 머리, 수염과 가장 비슷한 선택지를 고른다.</summary>
public static class PhotoLook
{
    /// <summary>머리카락이 이보다 적게(칸) 보이면 민머리로 본다.</summary>
    public const float BaldArea = 25f;
    private const float MinIrisRadius = 4f;
    /// <summary>뺨의 번들거림을 피하려고 밝기 순서에서 조금 어두운 쪽을 피부색으로 본다.</summary>
    private const float SkinShare = .45f;

    // 얼굴 점 번호: 수염이 나지 않고 앞머리에도 가리지 않는 뺨, 수염이 나는 자리들.
    private static readonly int[] Cheeks = { 50, 280, 101, 330, 118, 347 };
    private static readonly int[] Moustache = { 165, 391, 92, 322 };
    private static readonly int[] Chin = { 199, 200, 201, 421 };
    private static readonly int[] Jaw = { 214, 434, 135, 364, 192, 416 };

    /// <summary>같은 조명으로 찍은 지금 얼굴과 견줘 피부색을 다시 고른다. 조명과 음영 때문에 생기는 치우침이 빠진다.</summary>
    public static void MatchSkin(PhotoFace photo, PhotoFace shown, CharacterAppearance target)
    {
        Color[] tones = AppearanceOptions.SkinTones;
        Vector3 used = ToLab(tones[target.GetChoice(AppearanceChoice.SkinTone)]);
        // 사진의 밝기는 노출에 따라 크게 달라지므로 치우침을 반만 고친다.
        Vector3 bias = (used - ToLab(Median(shown, Cheeks, SkinShare))) * .5f;
        bias.x = Mathf.Min(bias.x, 0f); // 밝게 찍힌 사진은 많아도 실제보다 어둡게 찍힌 사진은 드물다
        Vector3 wanted = ToLab(Median(photo, Cheeks, SkinShare)) + bias;
        target.SetChoice(AppearanceChoice.SkinTone, Nearest(wanted, tones, 1f, null));
    }

    public static void Apply(PhotoFace face, PhotoAlignment alignment, PhotoFaceAssets assets, CharacterAppearance target)
    {
        Color skin = Median(face, Cheeks, SkinShare);
        target.SetChoice(AppearanceChoice.SkinTone, Nearest(ToLab(skin), AppearanceOptions.SkinTones, 1f, null));

        byte[] silhouette = HairSilhouette.Read(alignment, position => face.PartAt(position) == PhotoPart.Hair);
        target.SetChoice(AppearanceChoice.HairStyle, NearestHairStyle(silhouette, assets.hairSilhouettes));
        if (HairSilhouette.Area(silhouette) >= BaldArea)
        {
            int color = NearestHairColor(ToLab(HairColor(face, alignment)));
            target.SetChoice(AppearanceChoice.HairColor, color);
            target.SetChoice(AppearanceChoice.BeardColor, color);
        }
        int beard = BeardStyle(face);
        target.SetChoice(AppearanceChoice.BeardStyle, beard);
        if (BeardStyles.All[beard].FullLength > 0f)
            target.SetChoice(AppearanceChoice.BeardColor, NearestHairColor(ToLab(Median(face, Chin))));
        if (TryReadEyeColor(face, out Color eye))
            // 눈동자는 속눈썹 그늘에 있어 제 색보다 어둡게 찍힌다.
            target.SetChoice(AppearanceChoice.EyeColor, Nearest(ToLab(eye * 1.7f), AppearanceOptions.EyeColors, .35f, null));
    }

    public static int NearestHairStyle(byte[] silhouette, byte[] styles)
    {
        if (HairSilhouette.Area(silhouette) < BaldArea)
            return 0;
        int best = 1;
        float bestOverlap = -1f;
        for (int style = 1; style < styles.Length / HairSilhouette.CellCount; style++)
        {
            float overlap = HairSilhouette.Overlap(silhouette,
                styles.AsSpan(style * HairSilhouette.CellCount, HairSilhouette.CellCount)) * Commonness(HairStyles.All[style]);
            // 정면 모습이 거의 같은 스타일끼리는 목록 앞쪽의 흔한 것을 고른다.
            if (overlap <= bestOverlap + .01f)
                continue;
            best = style;
            bestOverlap = overlap;
        }
        return best;
    }

    /// <summary>윤곽만으로는 결을 알 수 없으므로, 드문 결의 머리는 윤곽이 뚜렷이 더 맞을 때만 고른다.</summary>
    private static float Commonness(HairRecipe style) => style.Category switch
    {
        HairCategory.Braided => .86f,
        HairCategory.Curly => .93f,
        HairCategory.Tied => .95f,
        _ => 1f
    };

    /// <summary>염색한 색은 색기가 아주 뚜렷할 때만 고른다.</summary>
    private static int NearestHairColor(Vector3 wanted)
    {
        bool vivid = new Vector2(wanted.y, wanted.z).magnitude > 38f && (wanted.y > wanted.z || wanted.z < 0f || wanted.y < -8f);
        return Nearest(wanted, AppearanceOptions.HairColors, .8f, color =>
        {
            Vector3 lab = ToLab(color);
            bool natural = lab.y > -4f && lab.y < 34f && lab.z > -4f && lab.y < lab.z + 6f;
            // 어두운 갈색과 금발도 빛을 받으면 색기가 옅어지므로, 흰머리는 밝고 색이 거의 없을 때만 고른다.
            bool grey = lab.x > 30f && lab.x < 96f && new Vector2(lab.y, lab.z).magnitude < 6f;
            return (vivid || natural) && (!grey || (wanted.x > 42f && new Vector2(wanted.y, wanted.z).magnitude < 7f));
        });
    }

    /// <summary>뺨보다 얼마나 어두운지로 수염이 난 자리를 짐작한다.</summary>
    public static int BeardStyle(PhotoFace face)
    {
        float cheek = Lightness(Median(face, Cheeks));
        float moustache = Lightness(Median(face, Moustache)) / cheek, chin = Lightness(Median(face, Chin)) / cheek,
            jaw = Lightness(Median(face, Jaw)) / cheek;
        const float beard = .74f, patch = .60f, full = .46f, trimmed = .60f, stubble = .84f;
        if (jaw < beard && chin < beard)
            return jaw < full ? 3 : jaw < trimmed ? 9 : 2;
        // 일부만 어두우면 그늘일 수 있으므로 더 뚜렷할 때만 수염으로 본다.
        if (moustache < patch && chin < patch)
            return 8;
        if (moustache < full)
            return 4;
        if (chin < full)
            return 5;
        return moustache < stubble && chin < stubble && jaw < stubble ? 1 : 0;
    }

    private static Color HairColor(PhotoFace face, PhotoAlignment alignment)
    {
        var colors = new System.Collections.Generic.List<Color>();
        for (float y = .08f; y < .26f; y += .004f)
            for (float x = -.12f; x < .12f; x += .004f)
            {
                Vector2 position = PhotoFaceFit.ToPhoto(alignment.Invert(new Vector3(x, y, .05f)));
                if (face.PartAt(position) == PhotoPart.Hair)
                    colors.Add(face.Photo.Sample(position));
            }
        return colors.Count > 0 ? Median(colors) : AppearanceOptions.HairColors[1];
    }

    private static bool TryReadEyeColor(PhotoFace face, out Color color)
    {
        const int rightIris = 468, leftIris = 473;
        var colors = new System.Collections.Generic.List<Color>();
        foreach (int center in new[] { rightIris, leftIris })
            // 눈꺼풀에 가리는 위아래는 빼고, 동공과 테두리 사이의 좌우만 본다.
            foreach (int side in new[] { center + 1, center + 3 })
            {
                Vector2 middle = face.Landmarks[center], edge = face.Landmarks[side];
                if ((edge - middle).magnitude >= MinIrisRadius)
                    for (float share = .5f; share < .8f; share += .1f)
                        colors.Add(face.Photo.Sample(Vector2.Lerp(middle, edge, share)));
            }
        color = colors.Count > 0 ? Median(colors) : default;
        return colors.Count > 0;
    }

    private static Color Median(PhotoFace face, int[] landmarks, float share = .5f)
    {
        float reach = Vector2.Distance(face.Landmarks[33], face.Landmarks[263]) * .03f;
        var colors = new System.Collections.Generic.List<Color>();
        foreach (int landmark in landmarks)
            for (int i = 0; i < 9; i++)
                colors.Add(face.Photo.Sample((Vector2)face.Landmarks[landmark] + new Vector2(i % 3 - 1, i / 3 - 1) * reach));
        return Median(colors, share);
    }

    /// <param name="share">어두운 쪽부터 센 위치(0~1). 0.5면 가운데다.</param>
    private static Color Median(System.Collections.Generic.List<Color> colors, float share = .5f)
    {
        colors.Sort((a, b) => a.grayscale.CompareTo(b.grayscale));
        // 그 둘레의 여러 색을 평균해 잡티와 반사를 피한다.
        int first = (int)(colors.Count * (share - .1f)), last = Mathf.Max(first + 1, (int)(colors.Count * (share + .1f)));
        Color sum = Color.clear;
        for (int i = first; i < last; i++) sum += colors[i];
        return sum / (last - first);
    }

    /// <param name="lightness">밝기 차이를 색기 차이보다 얼마나 무겁게 볼지.</param>
    private static int Nearest(Vector3 wanted, Color[] options, float lightness, Predicate<Color> allowed)
    {
        int best = 0;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < options.Length; i++)
        {
            Vector3 gap = ToLab(options[i]) - wanted;
            gap.x *= lightness;
            if (gap.sqrMagnitude >= distance || allowed != null && !allowed(options[i]))
                continue;
            best = i;
            distance = gap.sqrMagnitude;
        }
        return best;
    }

    private static float Lightness(Color color) => Mathf.Max(ToLab(color).x, 1f);

    /// <summary>사람 눈에 보이는 차이와 거리가 비슷한 CIE Lab 색.</summary>
    private static Vector3 ToLab(Color color)
    {
        Color linear = color.linear;
        float x = Curve((.4124f * linear.r + .3576f * linear.g + .1805f * linear.b) / .9505f);
        float y = Curve(.2126f * linear.r + .7152f * linear.g + .0722f * linear.b);
        float z = Curve((.0193f * linear.r + .1192f * linear.g + .9505f * linear.b) / 1.089f);
        return new Vector3(116f * y - 16f, 500f * (x - y), 200f * (y - z));
    }

    private static float Curve(float value) =>
        value > .008856f ? Mathf.Pow(value, 1f / 3f) : 7.787f * value + 16f / 116f;
}
