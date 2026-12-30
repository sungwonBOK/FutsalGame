using System;
using UnityEngine;

/// <summary>한 부위를 합성하는 데 쓰는 원본 텍스처. 그 부위에 없는 것은 비워 둔다.</summary>
public struct HeadTextureSources
{
    public Texture Skin, HairMask, ScalpMap, BrowMask, BrowMaskMore, DetailMask, Relief;
}

/// <summary>피부색, 짧은 머리, 눈썹, 수염을 색 텍스처와 법선 텍스처로 합성한다. 캐릭터마다 하나씩 가진다.</summary>
public sealed class AppearanceHeadTexture : IDisposable
{
    /// <summary>중립 피부 텍스처의 평균 밝기(선형). build_textures.py의 값과 같아야 한다.</summary>
    public const float NeutralLevel = 0.62f;

    private const int ColorPass = 0, ReliefPass = 1;

    private static readonly int HairMask = Shader.PropertyToID("_HairMask");
    private static readonly int ScalpMap = Shader.PropertyToID("_ScalpMap");
    private static readonly int BrowMask = Shader.PropertyToID("_BrowMask");
    private static readonly int BrowMaskMore = Shader.PropertyToID("_BrowMaskMore");
    private static readonly int DetailMask = Shader.PropertyToID("_DetailMask");
    private static readonly int ReliefMap = Shader.PropertyToID("_ReliefMap");
    private static readonly int HasRelief = Shader.PropertyToID("_HasRelief");
    private static readonly int DetailWeights = Shader.PropertyToID("_DetailWeights");
    private static readonly int SkinColor = Shader.PropertyToID("_SkinTint");
    private static readonly int SkinExtra = Shader.PropertyToID("_SkinExtra");
    private static readonly int HairColor = Shader.PropertyToID("_HairTint");
    private static readonly int BeardColor = Shader.PropertyToID("_BeardTint");
    private static readonly int HairWeights = Shader.PropertyToID("_HairWeights");
    private static readonly int ScalpPaint = Shader.PropertyToID("_ScalpPaint");
    private static readonly int ScalpBare = Shader.PropertyToID("_ScalpBare");
    private static readonly int BrowWeights = Shader.PropertyToID("_BrowWeights");
    private static readonly int BrowWeightsMore = Shader.PropertyToID("_BrowWeightsMore");

    private readonly RenderTexture color, relief;
    private readonly Material material;
    private readonly HeadTextureSources sources;

    public Texture Color => color;
    /// <summary>모공·주름·털의 법선. 원본 높이가 없는 부위는 null이다.</summary>
    public Texture Relief => relief;
    /// <summary>그래픽 장치가 초기화되면 내용이 사라지므로 다시 그려야 한다.</summary>
    public bool IsLost => !color.IsCreated() || (relief != null && !relief.IsCreated());

    public AppearanceHeadTexture(Shader shader, HeadTextureSources sources, int size)
    {
        this.sources = sources;
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture(HairMask, sources.HairMask);
        material.SetTexture(ScalpMap, sources.ScalpMap);
        material.SetTexture(BrowMask, OrBlack(sources.BrowMask));
        material.SetTexture(BrowMaskMore, OrBlack(sources.BrowMaskMore));
        material.SetTexture(DetailMask, OrBlack(sources.DetailMask));
        material.SetTexture(ReliefMap, OrBlack(sources.Relief));
        material.SetFloat(HasRelief, sources.Relief != null ? 1f : 0f);
        color = Target(size, RenderTextureReadWrite.sRGB, "Color");
        if (sources.Relief != null)
            relief = Target(size, RenderTextureReadWrite.Linear, "Relief");
    }

    private RenderTexture Target(int size, RenderTextureReadWrite space, string name) =>
        new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, space)
        {
            name = "Appearance " + sources.Skin.name + " " + name,
            useMipMap = true,
            autoGenerateMips = true,
            anisoLevel = 4,
            wrapMode = TextureWrapMode.Repeat, // 모델의 부위별 UV가 0~1 밖의 타일에 놓여 있다
            hideFlags = HideFlags.HideAndDontSave
        };

    public void Compose(CharacterAppearance appearance)
    {
        material.SetVector(SkinColor, SkinTint(appearance));
        material.SetVector(SkinExtra, new Vector4(appearance.GetSlider(AppearanceSlider.Blush),
            appearance.GetSlider(AppearanceSlider.SkinShine), Mathf.Pow(2.2f, appearance.GetSlider(AppearanceSlider.BrowStrength)), 0f));
        material.SetVector(HairColor, AppearanceOptions.HairColors[appearance.GetChoice(AppearanceChoice.HairColor)].linear);
        material.SetVector(BeardColor, AppearanceOptions.HairColors[appearance.GetChoice(AppearanceChoice.BeardColor)].linear);

        BeardRecipe beard = BeardStyles.All[appearance.GetChoice(AppearanceChoice.BeardStyle)];
        material.SetVector(HairWeights, new Vector4(1f, beard.Full, beard.Moustache, beard.Chin) * (beard.HasStrands ? 1.9f : 1f));
        HairRecipe hair = HairStyles.All[appearance.GetChoice(AppearanceChoice.HairStyle)];
        material.SetVector(ScalpPaint, new Vector4(hair.SideShadow, hair.TopShadow, hair.FadeFrom * .9f, Mathf.Max(hair.FadeTo, .02f)));
        material.SetVector(ScalpBare, new Vector4(HairBuilder.RecedingOf(hair, appearance.GetSlider(AppearanceSlider.Hairline)), hair.BaldCrown));

        Vector4 brow = Vector4.zero, browMore = Vector4.zero;
        int browStyle = appearance.GetChoice(AppearanceChoice.BrowStyle);
        if (browStyle < 4) brow[browStyle] = 1f;
        else browMore[browStyle - 4] = 1f;
        material.SetVector(BrowWeights, brow);
        material.SetVector(BrowWeightsMore, browMore);
        // 유니티의 검은 텍스처는 알파가 1일 수 있으므로, 마스크가 없는 부위는 진하기도 0으로 둔다.
        material.SetVector(DetailWeights, sources.DetailMask != null
            ? new Vector4(Amount(appearance, AppearanceSlider.Wrinkles), Amount(appearance, AppearanceSlider.Freckles),
                Amount(appearance, AppearanceSlider.EyeShade), Amount(appearance, AppearanceSlider.LipColor))
            : Vector4.zero);
        Graphics.Blit(sources.Skin, color, material, ColorPass);
        if (relief != null)
            Graphics.Blit(sources.Skin, relief, material, ReliefPass);
    }

    private static Texture OrBlack(Texture texture) => texture != null ? texture : Texture2D.blackTexture;

    private static float Amount(CharacterAppearance appearance, AppearanceSlider slider) =>
        Mathf.Max(0f, appearance.GetSlider(slider));

    /// <summary>중립 피부 텍스처에 곱하면 고른 피부색이 되는 선형 색.</summary>
    public static Vector4 SkinTint(CharacterAppearance appearance)
    {
        Color tone = AppearanceOptions.SkinTones[appearance.GetChoice(AppearanceChoice.SkinTone)].linear;
        float light = Mathf.Pow(1.35f, appearance.GetSlider(AppearanceSlider.SkinLightness));
        float warm = appearance.GetSlider(AppearanceSlider.SkinWarmth);
        return new Vector4(tone.r * light * (1f + .06f * warm), tone.g * light * (1f - .04f * warm),
            tone.b * light * (1f - .16f * warm), NeutralLevel) / NeutralLevel;
    }

    public void Dispose()
    {
        Release(material);
        foreach (RenderTexture target in new[] { color, relief })
        {
            if (target == null)
                continue;
            target.Release();
            Release(target);
        }
    }

    private static void Release(UnityEngine.Object item)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(item);
        else UnityEngine.Object.DestroyImmediate(item);
    }
}
