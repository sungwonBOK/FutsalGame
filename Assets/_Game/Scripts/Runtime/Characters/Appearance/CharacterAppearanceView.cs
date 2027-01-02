using System;
using UnityEngine;

/// <summary>외형 값을 캐릭터 모델에 입힌다. 표현만 바꾸며 충돌체, 이동, 판정에는 영향을 주지 않는다.</summary>
public sealed class CharacterAppearanceView : MonoBehaviour
{
    [SerializeField] private AppearanceAssets assets;
    [Tooltip("캐릭터 모델 전체를 감싸는 트랜스폼(Animator의 자식).")]
    [SerializeField] private Transform body;
    [SerializeField] private SkinnedMeshRenderer skin;
    [SerializeField] private SkinnedMeshRenderer eyes;
    [SerializeField] private SkinnedMeshRenderer lashes;
    [SerializeField] private SkinnedMeshRenderer brows;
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
    private static readonly int BrowPlace = Shader.PropertyToID("_BrowPlace");
    private static readonly int BrowTurn = Shader.PropertyToID("_BrowTurn");
    /// <summary>경기 중에는 멀리서 보이므로 얼굴 텍스처를 작게 쓴다.</summary>
    private const int MatchFaceSize = 1024, CloseUpFaceSize = 2048;
    /// <summary>눈썹 그림이 판 위에서 움직이는 범위: 위아래, 좌우(판 크기 대비), 기울기(도), 굵기와 길이의 배율 변화.</summary>
    private const float BrowRise = .16f, BrowSlide = .07f, BrowTiltRange = 9f, BrowThick = .35f, BrowLong = .16f;

    private static readonly Color LashColor = new Color(.05f, .04f, .035f, .85f);

    private AppearanceBoneRig rig;
    private AppearanceMorphs morphs;
    private AppearanceHeadTexture faceTexture;
    private FaceSculptSurface skinSurface;
    private ShapedMesh skinMesh;
    private ShapedMesh[] shaped;
    private readonly FaceSculpt shownSculpt = new FaceSculpt();
    private Vector3[] shift, rootShift;
    private float[] weights, shownWeights;
    private Matrix4x4 toHead;
    private bool reshaped, moved;
    private int shapeStamp;
    private FaceSurfacePicker picker;
    private HairPart hair, beard;
    private int faceSize = MatchFaceSize;
    private MaterialPropertyBlock block;
    private string[] skinParts;

    public CharacterAppearance Current { get; private set; }
    /// <summary>머리 기준 좌표. 머리카락·얼굴 빚기·사진 맞춤이 이 좌표를 쓴다.</summary>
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
        Reshape();
        faceTexture.Compose(Current);
        ApplySkin();
        ApplyBrows();
        ApplyHair();
        ApplyBoots();
    }

    /// <summary>팀 유니폼을 입힌다. 피부와 머리색은 팀과 상관없이 그대로 둔다.</summary>
    public void SetTeamKit(bool blueTeam)
    {
        if (!Prepare())
            return;
        TeamKit kit = blueTeam ? TeamKit.Blue : TeamKit.Red;
        Dress(shirt, assets.kitShirt, kit.Primary, kit.Secondary, kit.Accent, kit.Secondary);
        Dress(shorts, assets.kitShorts, kit.Secondary, kit.Primary, kit.Accent, kit.Accent);
        Dress(socks, assets.kitSocks, kit.Primary, kit.Secondary, kit.Accent, kit.Accent);
    }

    /// <summary>깃·소매 끝·밑단처럼 이름이 Trim으로 끝나는 조각은 무늬 없이 한 색으로 칠한다.</summary>
    private void Dress(SkinnedMeshRenderer cloth, Texture pattern, Color primary, Color secondary, Color accent, Color trim)
    {
        Material[] materials = cloth.sharedMaterials;
        for (int i = 0; i < materials.Length; i++)
        {
            bool isTrim = materials[i] != null && materials[i].name.EndsWith("Trim");
            block.Clear();
            block.SetTexture(BaseMap, isTrim ? Texture2D.blackTexture : pattern);
            block.SetColor(BaseColor, isTrim ? trim : primary);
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
        rig?.SettleShoulders();
        if (faceSize == CloseUpFaceSize)
            rig?.StandUpright();
        if (Current != null && faceTexture.IsLost)
            faceTexture.Compose(Current);
    }

    private void OnDestroy()
    {
        faceTexture?.Dispose();
        if (shaped != null)
            foreach (ShapedMesh mesh in shaped)
                mesh.Dispose();
        hair?.Dispose();
        beard?.Dispose();
        picker?.Dispose();
    }

    private bool Prepare()
    {
        if (rig != null)
            return true;
        if (assets == null || assets.morphs == null || body == null || skin == null || eyes == null || lashes == null || brows == null ||
            shirt == null || shorts == null || socks == null || shoes == null)
        {
            Debug.LogWarning("[CharacterAppearanceView] 외형 참조가 비어 있어 커스터마이징을 적용할 수 없습니다.", this);
            return false;
        }

        block = new MaterialPropertyBlock();
        var bones = new AppearanceBoneRig(body);
        if (bones.MissingBones.Count > 0)
        {
            Debug.LogWarning("[CharacterAppearanceView] 모델에 없는 뼈: " + string.Join(", ", bones.MissingBones), this);
            return false;
        }
        rig = bones;
        morphs = AppearanceMorphs.From(assets.morphs);
        shift = new Vector3[morphs.PointCount];
        weights = new float[morphs.MorphCount];
        shownWeights = new float[morphs.MorphCount];

        skinParts = PartNames(skin);
        toHead = rig.ToHead(skin);
        skinSurface = FaceSculptSurface.For(skin.sharedMesh, skinParts, toHead);
        skinMesh = Shaped(skin, skinSurface);
        shaped = new[]
        {
            skinMesh, Shaped(eyes, FaceSculptSurface.For(eyes.sharedMesh, new[] { "Eyes" }, rig.ToHead(eyes))),
            Shaped(lashes, FaceSculptSurface.For(lashes.sharedMesh, null, rig.ToHead(lashes))),
            Shaped(brows, FaceSculptSurface.For(brows.sharedMesh, null, rig.ToHead(brows))),
            Shaped(shirt, null), Shaped(shorts, null), Shaped(socks, null)
        };
        rootShift = new Vector3[skinMesh.Rest.Length];

        faceTexture = CreateFaceTexture();
        hair = HairPart.OnHead(rig.Head, gameObject.layer, assets.hair);
        beard = HairPart.OnSkin(skin, assets.hair);
        return true;
    }

    private ShapedMesh Shaped(SkinnedMeshRenderer renderer, FaceSculptSurface surface)
    {
        morphs.TryGetFollower(renderer.name, out AppearanceMorphs.Follower follower);
        return new ShapedMesh(renderer, follower, surface);
    }

    /// <summary>조절값이나 빚은 모양이 바뀐 메시만 다시 만든다. 얼굴만 고치는 동안 옷은 그대로 둔다.</summary>
    private void Reshape()
    {
        morphs.Weights(Current, weights);
        bool sculpted = !shownSculpt.SameAs(Current.Sculpt), blended = false, skinChanged = false;
        moved = Array.Exists(weights, each => each > 0f);
        foreach (ShapedMesh mesh in shaped)
        {
            bool changed = !reshaped || (mesh.Sculpts && sculpted) ||
                (mesh.Follower != null && AppearanceMorphs.Differs(mesh.Follower, shownWeights, weights));
            if (!changed)
                continue;
            if (!blended && moved)
            {
                morphs.Blend(weights, shift);
                blended = true;
            }
            mesh.Show(moved ? shift : null, Current.Sculpt);
            skinChanged |= mesh == skinMesh;
        }
        reshaped = true;
        shownSculpt.CopyFrom(Current.Sculpt);
        Array.Copy(weights, shownWeights, weights.Length);
        if (!skinChanged)
            return;
        shapeStamp++;
        if (!moved)
            return;
        // 머리카락과 수염은 뿌리내린 피부가 조절값으로 움직인 만큼 따라간다(빚은 모양은 가닥이 스스로 따른다).
        skinMesh.Follower.Move(shift, skinMesh.Rest, rootShift);
        for (int i = 0; i < rootShift.Length; i++)
            rootShift[i] = toHead.MultiplyVector(rootShift[i] - skinMesh.Rest[i]);
    }

    private AppearanceHeadTexture CreateFaceTexture() => new AppearanceHeadTexture(assets.headComposeShader, new HeadTextureSources
    {
        Skin = assets.skinFace, HairMask = assets.faceHairMask, ScalpMap = assets.scalpMap,
        DetailMask = assets.faceDetailMask, Relief = assets.faceRelief
    }, faceSize);

    /// <summary>재질 이름에서 부위 이름만 뽑는다(Face.1 → Face).</summary>
    private static string[] PartNames(SkinnedMeshRenderer renderer) => Array.ConvertAll(renderer.sharedMaterials,
        material => material != null ? material.name.Split('.')[0] : "");

    private void ApplySkin()
    {
        Vector4 tint = AppearanceHeadTexture.SkinTint(Current);
        float shine = .44f * (1f + .35f * Current.GetSlider(AppearanceSlider.SkinShine));
        for (int i = 0; i < skinParts.Length; i++)
        {
            if (skinParts[i] == "Face") SetPart(skin, i, faceTexture.Color, Vector4.one, .60f, faceTexture.Relief);
            else SetPart(skin, i, assets.skinBody, tint, shine);
        }
        SetPart(eyes, 0, assets.iris, AppearanceOptions.EyeColors[Current.GetChoice(AppearanceChoice.EyeColor)].linear, .9f);
        block.Clear();
        block.SetColor(BaseColor, new Color(LashColor.r, LashColor.g, LashColor.b,
            Mathf.Clamp01(LashColor.a * (1f + .6f * Current.GetSlider(AppearanceSlider.LashLength)))));
        lashes.SetPropertyBlock(block);
    }

    /// <summary>눈썹은 피부 위의 판에 그려, 모양을 고르고 위치·기울기·굵기·길이를 피부와 따로 옮긴다.</summary>
    private void ApplyBrows()
    {
        Texture2D[] styles = assets.brows;
        int style = Mathf.Min(Current.GetChoice(AppearanceChoice.BrowStyle), styles.Length - 1);
        Color color = AppearanceOptions.HairColors[Current.GetChoice(AppearanceChoice.HairColor)].linear * .55f;
        color.a = Mathf.Clamp01(.86f * Mathf.Pow(2.2f, Current.GetSlider(AppearanceSlider.BrowStrength)));
        block.Clear();
        block.SetTexture(BaseMap, styles[style]);
        block.SetColor(BaseColor, color);
        block.SetVector(BrowPlace, new Vector4(BrowSlide * Current.GetSlider(AppearanceSlider.BrowSpacing),
            BrowRise * Current.GetSlider(AppearanceSlider.BrowHeight),
            1f + BrowLong * Current.GetSlider(AppearanceSlider.BrowLength),
            1f + BrowThick * Current.GetSlider(AppearanceSlider.BrowThickness)));
        block.SetFloat(BrowTurn, BrowTiltRange * Mathf.Deg2Rad * Current.GetSlider(AppearanceSlider.BrowTilt));
        brows.SetPropertyBlock(block);
    }

    /// <summary>축구화는 그림의 밝기는 살리고 고른 색으로 물들인다.</summary>
    private void ApplyBoots()
    {
        Color boot = AppearanceOptions.BootColors[Current.GetChoice(AppearanceChoice.BootColor)].linear;
        for (int i = 0; i < shoes.sharedMaterials.Length; i++)
            SetPart(shoes, i, assets.boots, boot, .5f);
    }

    private void ApplyHair()
    {
        int hairStyle = Current.GetChoice(AppearanceChoice.HairStyle), beardStyle = Current.GetChoice(AppearanceChoice.BeardStyle);
        HairRecipe recipe = HairStyles.All[hairStyle];
        var hairTweaks = new HairTweaks(Current.GetSlider(AppearanceSlider.HairLength), Current.GetSlider(AppearanceSlider.HairVolume),
            Current.GetSlider(AppearanceSlider.HairCurl), Mathf.Max(0f, Current.GetSlider(AppearanceSlider.Hairline)));
        var beardTweaks = new HairTweaks(Current.GetSlider(AppearanceSlider.BeardLength), 0f, 0f, 0f);

        Vector3[] roots = moved ? rootShift : null;
        hair.Show(recipe.PaintOnly ? null : Grown(false, hairStyle, hairTweaks), Current.Sculpt, shapeStamp, roots);
        beard.Show(BeardStyles.All[beardStyle].HasStrands ? Grown(true, beardStyle, beardTweaks) : null, Current.Sculpt, shapeStamp, roots);
        bool curly = recipe.CurlyTexture || hairTweaks.Curl > .35f;
        SetPart(hair.Renderer, 0, curly ? assets.hairCurls : assets.hairStrands,
            AppearanceOptions.HairColors[Current.GetChoice(AppearanceChoice.HairColor)].linear, curly ? .28f : .45f);
        SetPart(beard.Renderer, 0, assets.hairStrands,
            AppearanceOptions.HairColors[Current.GetChoice(AppearanceChoice.BeardColor)].linear, .22f);
    }

    private HairMeshPool.Entry Grown(bool onBeard, int style, HairTweaks tweaks) =>
        HairMeshPool.Acquire(new HairMeshPool.Key(skinSurface.Source, onBeard, style, tweaks), skinParts, toHead, assets, shaped[4].Source);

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
