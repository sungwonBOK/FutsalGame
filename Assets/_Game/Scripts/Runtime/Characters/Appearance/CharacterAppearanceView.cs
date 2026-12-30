using System;
using UnityEngine;

/// <summary>외형 값을 캐릭터 모델에 입힌다. 표현만 바꾸며 충돌체, 이동, 판정에는 영향을 주지 않는다.</summary>
public sealed class CharacterAppearanceView : MonoBehaviour
{
    [SerializeField] private AppearanceAssets assets;
    [Tooltip("캐릭터 모델 전체를 감싸는 트랜스폼(Animator의 자식).")]
    [SerializeField] private Transform body;
    [SerializeField] private SkinnedMeshRenderer skin;
    [SerializeField] private SkinnedMeshRenderer lashes;
    [SerializeField] private SkinnedMeshRenderer shirt;
    [SerializeField] private SkinnedMeshRenderer shorts;
    [SerializeField] private SkinnedMeshRenderer socks;
    [SerializeField] private SkinnedMeshRenderer shoes;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
    private static readonly int BumpMap = Shader.PropertyToID("_BumpMap");
    private static readonly int Secondary = Shader.PropertyToID("_Secondary");
    private static readonly int Accent = Shader.PropertyToID("_Accent");
    /// <summary>경기 중에는 멀리서 보이므로 얼굴 텍스처를 작게 쓴다.</summary>
    private const int MatchFaceSize = 1024, CloseUpFaceSize = 2048;

    private enum BootPart { Upper, Overlay, Trim, Sole }
    /// <summary>축구화 메시의 조각 순서대로 적은 부위.</summary>
    private static readonly BootPart[] BootParts =
    {
        BootPart.Trim, BootPart.Overlay, BootPart.Sole, BootPart.Upper, BootPart.Trim, BootPart.Sole,
        BootPart.Overlay, BootPart.Trim, BootPart.Trim, BootPart.Overlay, BootPart.Trim
    };

    private AppearanceBoneRig rig;
    private AppearanceHeadTexture faceTexture;
    private AppearanceHeadTexture torsoTexture;
    private FaceSculptSurface skinSurface;
    private FaceSculptSurface lashSurface;
    private readonly FaceSculptMesh skinSculpt = new FaceSculptMesh();
    private readonly FaceSculptMesh lashSculpt = new FaceSculptMesh();
    private FaceSurfacePicker picker;
    private HairPart hair, beard;
    private int faceSize = MatchFaceSize;
    private MaterialPropertyBlock block;
    private string[] skinParts;

    public CharacterAppearance Current { get; private set; }
    public Transform Head => Prepare() ? rig.Head : null;

    /// <summary>얼굴을 가까이서 보는 화면에서 고해상도로 그린다. 처음 Apply하기 전에 부른다.</summary>
    public void UseCloseUpDetail()
    {
        if (faceSize == CloseUpFaceSize)
            return;
        faceSize = CloseUpFaceSize;
        faceTexture?.Dispose();
        faceTexture = rig != null ? CreateFaceTexture() : null;
    }

    public void Apply(CharacterAppearance appearance)
    {
        if (appearance == null || !Prepare())
            return;

        Current = appearance.Clone();
        rig.Apply(Current);
        skin.sharedMesh = skinSculpt.Show(skinSurface, Current.Sculpt);
        lashes.sharedMesh = lashSculpt.Show(lashSurface, Current.Sculpt);
        ComposeHead();
        ApplySkin();
        ApplyHair();
        ApplyBoots();
    }

    /// <summary>팀 유니폼을 입힌다. 피부와 머리색은 팀과 상관없이 그대로 둔다.</summary>
    public void SetTeamKit(bool blueTeam)
    {
        if (!Prepare())
            return;
        TeamKit kit = blueTeam ? TeamKit.Blue : TeamKit.Red;
        Dress(shirt, assets.kitShirt, kit.Primary, kit.Secondary, kit.Accent);
        Dress(shorts, assets.kitShorts, kit.Secondary, kit.Primary, kit.Accent);
        Dress(socks, assets.kitSocks, kit.Primary, kit.Secondary, kit.Accent);
    }

    private void Dress(SkinnedMeshRenderer cloth, Texture pattern, Color primary, Color secondary, Color accent)
    {
        for (int i = 0; i < cloth.sharedMaterials.Length; i++)
        {
            block.Clear();
            block.SetTexture(BaseMap, pattern);
            block.SetColor(BaseColor, primary);
            block.SetColor(Secondary, secondary);
            block.SetColor(Accent, accent);
            cloth.SetPropertyBlock(block, i);
        }
    }

    /// <summary>광선이 닿은 얼굴의 위치를 찾는다. 커스터마이징 화면에서 얼굴을 잡을 때만 쓴다.</summary>
    public bool TryGrabFace(Ray ray, out FaceGrab grab)
    {
        grab = default;
        if (!Prepare())
            return false;
        picker ??= new FaceSurfacePicker(skin, skinSurface);
        return picker.TryPick(ray, out grab);
    }

    private void Awake() => Prepare();

    private void LateUpdate()
    {
        rig?.HoldFaceStill();
        if (faceSize == CloseUpFaceSize)
            rig?.StandUpright();
        if (Current != null && (faceTexture.IsLost || torsoTexture.IsLost))
            ComposeHead();
    }

    private void OnDestroy()
    {
        faceTexture?.Dispose();
        torsoTexture?.Dispose();
        skinSculpt.Dispose();
        lashSculpt.Dispose();
        hair?.Dispose();
        beard?.Dispose();
        picker?.Dispose();
    }

    private bool Prepare()
    {
        if (rig != null)
            return true;
        if (assets == null || body == null || skin == null || lashes == null || shirt == null || shorts == null || socks == null || shoes == null)
        {
            Debug.LogWarning("[CharacterAppearanceView] 외형 참조가 비어 있어 커스터마이징을 적용할 수 없습니다.", this);
            return false;
        }

        block = new MaterialPropertyBlock();
        rig = new AppearanceBoneRig(body);
        if (rig.MissingBones.Count > 0)
            Debug.LogWarning("[CharacterAppearanceView] 모델에 없는 뼈: " + string.Join(", ", rig.MissingBones), this);

        skinParts = PartNames(skin);
        skinSurface = FaceSculptSurface.For(skin.sharedMesh, skinParts, HeadIndex(skin));
        lashSurface = FaceSculptSurface.For(lashes.sharedMesh, PartNames(lashes), HeadIndex(lashes));

        faceTexture = CreateFaceTexture();
        torsoTexture = new AppearanceHeadTexture(assets.headComposeShader, new HeadTextureSources
        {
            Skin = assets.skinTorso, HairMask = assets.torsoHairMask, ScalpMap = assets.torsoScalpMap
        }, 1024);
        hair = HairPart.OnHead(rig.Head, gameObject.layer, assets.hair);
        beard = HairPart.OnSkin(skin, assets.hair);
        return true;
    }

    private AppearanceHeadTexture CreateFaceTexture() => new AppearanceHeadTexture(assets.headComposeShader, new HeadTextureSources
    {
        Skin = assets.skinFace, HairMask = assets.faceHairMask, ScalpMap = assets.scalpMap, BrowMask = assets.faceBrowMask,
        BrowMaskMore = assets.faceBrowMaskMore, DetailMask = assets.faceDetailMask, Relief = assets.faceRelief
    }, faceSize);

    /// <summary>재질 이름에서 부위 이름만 뽑는다(Face.1 → Face).</summary>
    private static string[] PartNames(SkinnedMeshRenderer renderer) => Array.ConvertAll(renderer.sharedMaterials,
        material => material != null ? material.name.Split('.')[0] : "");

    private static int HeadIndex(SkinnedMeshRenderer renderer) =>
        Array.FindIndex(renderer.bones, bone => bone != null && bone.name == AppearanceBoneRig.HeadBone);

    private void ComposeHead()
    {
        faceTexture.Compose(Current);
        torsoTexture.Compose(Current);
    }

    private void ApplySkin()
    {
        Vector4 tint = AppearanceHeadTexture.SkinTint(Current);
        float shine = .44f * (1f + .35f * Current.GetSlider(AppearanceSlider.SkinShine));
        for (int i = 0; i < skinParts.Length; i++)
        {
            switch (skinParts[i])
            {
                case "Face": SetPart(skin, i, faceTexture.Color, Vector4.one, .60f, faceTexture.Relief); break;
                case "Torso": SetPart(skin, i, torsoTexture.Color, Vector4.one, .56f); break;
                case "Arms": SetPart(skin, i, assets.skinArms, tint, shine); break;
                case "Legs": SetPart(skin, i, assets.skinLegs, tint, shine); break;
                case "EyeSocket": SetPart(skin, i, null, tint * .35f, .3f); break;
                case "Pupils":
                case "Sclera":
                    Color eye = AppearanceOptions.EyeColors[Current.GetChoice(AppearanceChoice.EyeColor)];
                    SetPart(skin, i, assets.iris, eye.linear, .86f);
                    break;
            }
        }
    }

    /// <summary>갑피는 고른 색, 뒤꿈치와 덧댄 곳은 그보다 짙은 색, 끈과 밑창은 색에 어울리는 흰색이나 검은색으로 칠한다.</summary>
    private void ApplyBoots()
    {
        Color boot = AppearanceOptions.BootColors[Current.GetChoice(AppearanceChoice.BootColor)].linear;
        bool dark = boot.grayscale < .1f;
        Color deep = dark ? boot * 2.6f : boot * .38f, trim = dark ? new Color(.62f, .64f, .66f) : new Color(.80f, .81f, .83f), sole = new Color(.035f, .037f, .042f);
        for (int i = 0; i < shoes.sharedMaterials.Length; i++)
        {
            BootPart part = i < BootParts.Length ? BootParts[i] : BootPart.Upper;
            Color color = part == BootPart.Upper ? boot : part == BootPart.Overlay ? deep : part == BootPart.Trim ? trim : sole;
            SetPart(shoes, i, null, color, part == BootPart.Upper ? .52f : .40f);
        }
    }

    private void ApplyHair()
    {
        int hairStyle = Current.GetChoice(AppearanceChoice.HairStyle), beardStyle = Current.GetChoice(AppearanceChoice.BeardStyle);
        HairRecipe recipe = HairStyles.All[hairStyle];
        var hairTweaks = new HairTweaks(Current.GetSlider(AppearanceSlider.HairLength), Current.GetSlider(AppearanceSlider.HairVolume),
            Current.GetSlider(AppearanceSlider.HairCurl), Mathf.Max(0f, Current.GetSlider(AppearanceSlider.Hairline)));
        var beardTweaks = new HairTweaks(Current.GetSlider(AppearanceSlider.BeardLength), 0f, 0f, 0f);

        hair.Show(recipe.PaintOnly ? null : Grown(false, hairStyle, hairTweaks), Current.Sculpt);
        beard.Show(BeardStyles.All[beardStyle].HasStrands ? Grown(true, beardStyle, beardTweaks) : null, Current.Sculpt);
        bool curly = recipe.CurlyTexture || hairTweaks.Curl > .35f;
        SetPart(hair.Renderer, 0, curly ? assets.hairCurls : assets.hairStrands,
            AppearanceOptions.HairColors[Current.GetChoice(AppearanceChoice.HairColor)].linear, curly ? .28f : .45f);
        SetPart(beard.Renderer, 0, assets.hairStrands,
            AppearanceOptions.HairColors[Current.GetChoice(AppearanceChoice.BeardColor)].linear, .22f);
    }

    private HairMeshPool.Entry Grown(bool onBeard, int style, HairTweaks tweaks) =>
        HairMeshPool.Acquire(new HairMeshPool.Key(skinSurface.Source, onBeard, style, tweaks), skinParts, HeadIndex(skin), assets);

    /// <summary>재질을 복제하지 않고 이 캐릭터의 한 부위만 바꾼다. 색은 이미 선형이므로 벡터로 넣는다.</summary>
    private void SetPart(Renderer target, int index, Texture map, Vector4 linearColor, float smoothness, Texture relief = null)
    {
        block.Clear();
        if (map != null)
            block.SetTexture(BaseMap, map);
        if (relief != null)
            block.SetTexture(BumpMap, relief);
        linearColor.w = 1f;
        block.SetVector(BaseColor, linearColor);
        block.SetFloat(Smoothness, smoothness);
        target.SetPropertyBlock(block, index);
    }
}
