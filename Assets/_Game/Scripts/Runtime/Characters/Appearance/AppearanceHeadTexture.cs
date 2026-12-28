using System;
using UnityEngine;

/// <summary>피부색, 짧은 머리, 눈썹, 수염을 한 장의 텍스처로 합성한다. 캐릭터마다 하나씩 가진다.</summary>
public sealed class AppearanceHeadTexture : IDisposable
{
    /// <summary>중립 피부 텍스처의 평균 밝기(선형). build_textures.py의 값과 같아야 한다.</summary>
    public const float NeutralLevel = 0.62f;

    private static readonly int HairMask = Shader.PropertyToID("_HairMask");
    private static readonly int BrowMask = Shader.PropertyToID("_BrowMask");
    private static readonly int DetailMask = Shader.PropertyToID("_DetailMask");
    private static readonly int DetailWeights = Shader.PropertyToID("_DetailWeights");
    private static readonly int SkinColor = Shader.PropertyToID("_SkinTint");
    private static readonly int HairColor = Shader.PropertyToID("_HairTint");
    private static readonly int BeardColor = Shader.PropertyToID("_BeardTint");
    private static readonly int HairWeights = Shader.PropertyToID("_HairWeights");
    private static readonly int BrowWeights = Shader.PropertyToID("_BrowWeights");

    private readonly RenderTexture target;
    private readonly Material material;
    private readonly Texture skin;
    private readonly bool hasDetails;

    public Texture Texture => target;
    /// <summary>그래픽 장치가 초기화되면 내용이 사라지므로 다시 그려야 한다.</summary>
    public bool IsLost => !target.IsCreated();

    public AppearanceHeadTexture(Shader shader, Texture skin, Texture hairMask, Texture browMask,
        Texture detailMask, int size)
    {
        this.skin = skin;
        material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture(HairMask, hairMask);
        material.SetTexture(BrowMask, browMask != null ? browMask : Texture2D.blackTexture);
        material.SetTexture(DetailMask, detailMask != null ? detailMask : Texture2D.blackTexture);
        hasDetails = detailMask != null;
        target = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
        {
            name = "Appearance " + skin.name,
            useMipMap = true,
            autoGenerateMips = true,
            anisoLevel = 4,
            wrapMode = TextureWrapMode.Repeat, // 모델의 부위별 UV가 0~1 밖의 타일에 놓여 있다
            hideFlags = HideFlags.HideAndDontSave
        };
    }

    public void Compose(CharacterAppearance appearance, bool scalpPainted)
    {
        material.SetVector(SkinColor, SkinTint(appearance));
        material.SetVector(HairColor, AppearanceOptions.HairColors[appearance.GetChoice(AppearanceChoice.HairColor)].linear);
        material.SetVector(BeardColor, AppearanceOptions.HairColors[appearance.GetChoice(AppearanceChoice.BeardColor)].linear);
        Vector4 weights = BeardWeights(appearance.GetChoice(AppearanceChoice.BeardStyle));
        weights.x = scalpPainted ? 0.88f : 0f;
        material.SetVector(HairWeights, weights);
        Vector4 brow = Vector4.zero;
        brow[appearance.GetChoice(AppearanceChoice.BrowStyle)] = 1f;
        material.SetVector(BrowWeights, brow);
        // 유니티의 검은 텍스처는 알파가 1일 수 있으므로, 마스크가 없는 부위는 진하기도 0으로 둔다.
        material.SetVector(DetailWeights, hasDetails
            ? new Vector4(Amount(appearance, AppearanceSlider.Wrinkles), Amount(appearance, AppearanceSlider.Freckles),
                Amount(appearance, AppearanceSlider.EyeShade), Amount(appearance, AppearanceSlider.LipColor))
            : Vector4.zero);
        Graphics.Blit(skin, target, material);
    }

    private static float Amount(CharacterAppearance appearance, AppearanceSlider slider) =>
        Mathf.Max(0f, appearance.GetSlider(slider));

    /// <summary>중립 피부 텍스처에 곱하면 고른 피부색이 되는 선형 색.</summary>
    public static Vector4 SkinTint(CharacterAppearance appearance)
    {
        Color tone = AppearanceOptions.SkinTones[appearance.GetChoice(AppearanceChoice.SkinTone)].linear;
        return new Vector4(tone.r / NeutralLevel, tone.g / NeutralLevel, tone.b / NeutralLevel, 1f);
    }

    /// <summary>마스크 채널별 진하기: y 전체 수염, z 콧수염, w 턱수염.</summary>
    private static Vector4 BeardWeights(int style) => style switch
    {
        1 => new Vector4(0, .42f, 0, 0),
        2 => new Vector4(0, .75f, 0, 0),
        3 => new Vector4(0, 1.15f, 0, 0),
        4 => new Vector4(0, 0, 1.05f, 0),
        5 => new Vector4(0, 0, 0, 1.05f),
        6 => new Vector4(0, 0, 1.05f, 1.05f),
        _ => Vector4.zero
    };

    public void Dispose()
    {
        Release(material);
        target.Release();
        Release(target);
    }

    private static void Release(UnityEngine.Object item)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(item);
        else UnityEngine.Object.DestroyImmediate(item);
    }
}
