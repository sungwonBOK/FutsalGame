using System;
using UnityEngine;

/// <summary>사진에서 보이는 피부색, 눈동자색, 머리, 수염과 가장 비슷한 선택지를 고른다.</summary>
public static class PhotoLook
{
    private const int NaturalHairColors = 10;
    /// <summary>머리카락이 이보다 적게(칸) 보이면 민머리로 본다.</summary>
    private const float BaldArea = 25f;
    private const float MinIrisRadius = 4f;

    // 얼굴 점 번호: 수염이 나지 않는 뺨과 이마, 수염이 나는 자리들.
    private static readonly int[] Cheeks = { 50, 280, 101, 330, 118, 347 };
    private static readonly int[] Forehead = { 151, 9, 108, 337 };
    private static readonly int[] Moustache = { 165, 391, 92, 322 };
    private static readonly int[] Chin = { 199, 200, 201, 421 };
    private static readonly int[] Jaw = { 214, 434, 135, 364, 192, 416 };

    public static void Apply(PhotoFace face, PhotoAlignment alignment, PhotoFaceAssets assets, CharacterAppearance target)
    {
        Color skin = Median(face, Join(Cheeks, Forehead));
        target.SetChoice(AppearanceChoice.SkinTone, Nearest(skin, AppearanceOptions.SkinTones, AppearanceOptions.SkinTones.Length));

        byte[] silhouette = HairSilhouette.Read(alignment, position => face.PartAt(position) == PhotoPart.Hair);
        target.SetChoice(AppearanceChoice.HairStyle, NearestHairStyle(silhouette, assets.hairSilhouettes));
        if (HairSilhouette.Area(silhouette) >= BaldArea)
        {
            int color = Nearest(HairColor(face, alignment), AppearanceOptions.HairColors, NaturalHairColors);
            target.SetChoice(AppearanceChoice.HairColor, color);
            target.SetChoice(AppearanceChoice.BeardColor, color);
        }
        target.SetChoice(AppearanceChoice.BeardStyle, BeardStyle(face));
        if (TryReadEyeColor(face, out Color eye))
            target.SetChoice(AppearanceChoice.EyeColor, Nearest(eye, AppearanceOptions.EyeColors, AppearanceOptions.EyeColors.Length));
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
                styles.AsSpan(style * HairSilhouette.CellCount, HairSilhouette.CellCount));
            // 정면 모습이 거의 같은 스타일끼리는 목록 앞쪽의 흔한 것을 고른다.
            if (overlap <= bestOverlap + .01f)
                continue;
            best = style;
            bestOverlap = overlap;
        }
        return best;
    }

    /// <summary>뺨보다 얼마나 어두운지로 수염이 난 자리를 짐작한다.</summary>
    public static int BeardStyle(PhotoFace face)
    {
        float cheek = Lightness(Median(face, Cheeks));
        float moustache = Lightness(Median(face, Moustache)) / cheek, chin = Lightness(Median(face, Chin)) / cheek,
            jaw = Lightness(Median(face, Jaw)) / cheek;
        const float beard = .74f, patch = .68f, heavy = .5f, stubble = .84f;
        if (jaw < beard && chin < beard)
            return jaw < heavy ? 3 : 2;
        // 일부만 어두우면 그늘일 수 있으므로 더 뚜렷할 때만 수염으로 본다.
        if (moustache < patch && chin < patch)
            return 6;
        if (moustache < patch)
            return 4;
        if (chin < patch)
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

    private static Color Median(PhotoFace face, int[] landmarks)
    {
        float reach = Vector2.Distance(face.Landmarks[33], face.Landmarks[263]) * .03f;
        var colors = new System.Collections.Generic.List<Color>();
        foreach (int landmark in landmarks)
            for (int i = 0; i < 9; i++)
                colors.Add(face.Photo.Sample((Vector2)face.Landmarks[landmark] + new Vector2(i % 3 - 1, i / 3 - 1) * reach));
        return Median(colors);
    }

    private static Color Median(System.Collections.Generic.List<Color> colors)
    {
        colors.Sort((a, b) => a.grayscale.CompareTo(b.grayscale));
        // 밝기 가운데의 여러 색을 평균해 잡티와 반사를 피한다.
        int first = colors.Count * 2 / 5, last = Mathf.Max(first + 1, colors.Count * 3 / 5);
        Color sum = Color.clear;
        for (int i = first; i < last; i++) sum += colors[i];
        return sum / (last - first);
    }

    private static int Nearest(Color color, Color[] options, int count)
    {
        Vector3 wanted = ToLab(color);
        int best = 0;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            float next = (ToLab(options[i]) - wanted).sqrMagnitude;
            if (next >= distance)
                continue;
            best = i;
            distance = next;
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

    private static int[] Join(int[] a, int[] b)
    {
        var joined = new int[a.Length + b.Length];
        a.CopyTo(joined, 0);
        b.CopyTo(joined, a.Length);
        return joined;
    }
}
