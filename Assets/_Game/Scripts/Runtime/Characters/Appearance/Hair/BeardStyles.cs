using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>수염 하나의 설계값. 짧은 수염은 피부에 칠하고, 긴 수염은 그 위에 가닥을 더한다.</summary>
public sealed class BeardRecipe
{
    public string Name;
    /// <summary>피부에 칠하는 진하기: 전체, 콧수염, 턱.</summary>
    public float Full, Moustache, Chin;
    /// <summary>가닥의 길이(m). 0이면 칠하기만 한다.</summary>
    public float FullLength, MoustacheLength, ChinLength;
    /// <summary>턱끝으로 갈수록 더 길어지는 길이.</summary>
    public float Drop;
    public float Curl, Spread = .5f;
    /// <summary>구레나룻과 볼을 얼마나 비우는지(0~1).</summary>
    public float Trim;

    public bool HasStrands => FullLength > 0f || MoustacheLength > 0f || ChinLength > 0f;
}

/// <summary>수염 목록. 저장 값이 순서이므로 새 수염은 맨 뒤에만 추가한다.</summary>
public static class BeardStyles
{
    public static readonly BeardRecipe[] All =
    {
        new BeardRecipe { Name = "없음" },
        new BeardRecipe { Name = "까칠한 수염", Full = .42f, Moustache = .30f },
        new BeardRecipe { Name = "짧은 수염", Full = .85f, Moustache = .70f },
        new BeardRecipe { Name = "풍성한 수염", Full = 1f, Moustache = 1f, FullLength = .015f, MoustacheLength = .010f, ChinLength = .018f, Drop = .010f, Curl = .0014f },
        new BeardRecipe { Name = "콧수염", Moustache = 1f, MoustacheLength = .011f },
        new BeardRecipe { Name = "턱수염", Chin = 1f, ChinLength = .013f },
        new BeardRecipe { Name = "콧수염+턱", Moustache = 1f, Chin = 1f, MoustacheLength = .009f, ChinLength = .012f },
        // ---- 0.1.4에서 추가 ----
        new BeardRecipe { Name = "옅은 그늘", Full = .20f, Moustache = .16f },
        new BeardRecipe { Name = "짧은 콧수염+턱", Moustache = .75f, Chin = .8f },
        new BeardRecipe { Name = "다듬은 수염", Full = 1f, Moustache = .95f, FullLength = .0075f, MoustacheLength = .006f, ChinLength = .009f, Trim = .15f },
        new BeardRecipe { Name = "긴 수염", Full = 1f, Moustache = 1f, FullLength = .026f, MoustacheLength = .014f, ChinLength = .045f, Drop = .040f, Curl = .0022f, Spread = .35f },
        new BeardRecipe { Name = "아주 긴 수염", Full = 1f, Moustache = 1f, FullLength = .036f, MoustacheLength = .018f, ChinLength = .080f, Drop = .075f, Curl = .0026f, Spread = .25f },
        new BeardRecipe { Name = "굵은 콧수염", Moustache = 1f, MoustacheLength = .018f, Curl = .0006f },
        new BeardRecipe { Name = "긴 턱수염", Chin = 1f, ChinLength = .040f, Drop = .012f, Curl = .0012f, Spread = .2f },
        new BeardRecipe { Name = "턱선 수염", Full = .9f, FullLength = .007f, ChinLength = .010f, Trim = .55f }
    };

    public static readonly string[] Names = Array.ConvertAll(All, style => style.Name);

    /// <param name="length">사용자가 고른 길이 조절(-1~1).</param>
    public static HairMeshData Build(HairScalp scalp, BeardRecipe recipe, float length)
    {
        float scale = Mathf.Pow(1.8f, length);
        var random = new System.Random(29);
        var writer = new HairMeshWriter();
        List<HairRoot> roots = scalp.Scatter(true, .0024f, root => LengthAt(recipe, root) > .003f ? Mathf.Lerp(.0024f, .0032f, LengthAt(recipe, root) / .03f) : 0f, 7);
        foreach (HairRoot root in roots)
        {
            float grown = LengthAt(recipe, root) * scale * Random(.7f, 1.1f);
            bool lip = root.Place.y > .3f && root.Place.y >= root.Place.z;
            Vector3 outward = root.Normal, down = lip
                ? new Vector3(Mathf.Sign(root.Position.x) * Mathf.InverseLerp(0f, .02f, Mathf.Abs(root.Position.x)) * .9f, -.75f, 0f)
                : new Vector3(-root.Position.x * (1f - recipe.Spread) * 6f, -1f, .12f);
            Vector3 direction = (outward * (lip ? .10f : .20f) + down.normalized * .9f + new Vector3(Random(-1f, 1f), Random(-1f, 1f), Random(-1f, 1f)) * .11f).normalized;
            int steps = Mathf.Clamp(Mathf.CeilToInt(grown / .007f), 2, 10);
            Vector3 position = root.Position - outward * .001f;
            var path = new List<Vector3> { position };
            float phase = Random(0f, 6.28f);
            for (int i = 1; i <= steps; i++)
            {
                direction = (direction + down.normalized * .30f).normalized;
                position += direction * (grown / steps);
                Vector3 from = position - root.Position;
                // 살 속으로 파고들지 않게 뿌리의 접평면 위에 둔다.
                float inside = Vector3.Dot(from, outward);
                if (inside < .0005f * i && !(root.Place.w > .4f && position.y < root.Position.y - .012f))
                    position += outward * (.0005f * i - inside);
                float turn = phase + i * 1.9f;
                path.Add(position + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * (recipe.Curl * i / steps));
            }
            writer.Card(path, Random(.0019f, .0031f), root, (float)random.NextDouble() * .8f, random);
        }
        return writer.Finish("Beard " + recipe.Name);

        float Random(float from, float to) => from + (to - from) * (float)random.NextDouble();
    }

    private static float LengthAt(BeardRecipe recipe, HairRoot root)
    {
        float full = recipe.FullLength * Mathf.InverseLerp(.25f + recipe.Trim * .5f, .8f, root.Place.x) + recipe.Drop * root.Place.w * (root.Place.x > .4f ? 1f : 0f) * (recipe.FullLength > 0f ? 1f : 0f);
        if (root.Position.y > .012f && recipe.Trim > 0f)
            full *= 1f - Mathf.InverseLerp(.012f, .035f, root.Position.y) * recipe.Trim * 1.4f;
        float lip = root.Place.y > .35f ? recipe.MoustacheLength : 0f;
        float chin = root.Place.z > .35f ? recipe.ChinLength : 0f;
        return Mathf.Max(full, lip, chin);
    }
}
