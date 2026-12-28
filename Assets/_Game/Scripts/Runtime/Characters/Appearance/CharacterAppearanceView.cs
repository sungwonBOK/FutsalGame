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
    [SerializeField] private SkinnedMeshRenderer shoes;

    private const int BuzzCut = 1;

    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

    private AppearanceBoneRig rig;
    private AppearanceHeadTexture faceTexture;
    private AppearanceHeadTexture torsoTexture;
    private FaceSculptSurface skinSurface;
    private FaceSculptSurface lashSurface;
    private readonly FaceSculptMesh skinSculpt = new FaceSculptMesh();
    private readonly FaceSculptMesh lashSculpt = new FaceSculptMesh();
    private readonly FaceSculptMesh hairSculpt = new FaceSculptMesh();
    private FaceSurfacePicker picker;
    private MeshFilter hairFilter;
    private MeshRenderer hairRenderer;
    private MaterialPropertyBlock block;
    private string[] skinParts;

    public CharacterAppearance Current { get; private set; }
    public Transform Head => Prepare() ? rig.Head : null;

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
        Color boots = AppearanceOptions.BootColors[Current.GetChoice(AppearanceChoice.BootColor)];
        for (int i = 0; i < shoes.sharedMaterials.Length; i++)
            SetPart(shoes, i, null, boots.linear * 1.6f, .45f);
    }

    /// <summary>팀 유니폼을 입힌다. 피부와 머리색은 팀과 상관없이 그대로 둔다.</summary>
    public void SetTeamKit(bool blueTeam)
    {
        if (Prepare())
            SetPart(shirt, 0, blueTeam ? assets.shirtBlue : assets.shirtRed, Vector4.one, .2f);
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
        if (Current != null && (faceTexture.IsLost || torsoTexture.IsLost))
            ComposeHead();
    }

    private void OnDestroy()
    {
        faceTexture?.Dispose();
        torsoTexture?.Dispose();
        skinSculpt.Dispose();
        lashSculpt.Dispose();
        hairSculpt.Dispose();
        picker?.Dispose();
    }

    private bool Prepare()
    {
        if (rig != null)
            return true;
        if (assets == null || body == null || skin == null || lashes == null || shirt == null || shoes == null)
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

        faceTexture = new AppearanceHeadTexture(assets.headComposeShader, assets.skinFace, assets.faceHairMask,
            assets.faceBrowMask, assets.faceDetailMask, 1024);
        torsoTexture = new AppearanceHeadTexture(assets.headComposeShader, assets.skinTorso, assets.torsoHairMask,
            null, null, 1024);

        if (rig.Head != null)
        {
            var hair = new GameObject("Hair") { layer = gameObject.layer };
            hair.transform.SetParent(rig.Head, false);
            hairFilter = hair.AddComponent<MeshFilter>();
            hairRenderer = hair.AddComponent<MeshRenderer>();
            hairRenderer.sharedMaterial = assets.hair;
            hairRenderer.enabled = false;
        }
        return true;
    }

    /// <summary>재질 이름에서 부위 이름만 뽑는다(Face.1 → Face).</summary>
    private static string[] PartNames(SkinnedMeshRenderer renderer) => Array.ConvertAll(renderer.sharedMaterials,
        material => material != null ? material.name.Split('.')[0] : "");

    private static int HeadIndex(SkinnedMeshRenderer renderer) =>
        Array.FindIndex(renderer.bones, bone => bone != null && bone.name == AppearanceBoneRig.HeadBone);

    private void ComposeHead()
    {
        int style = Current.GetChoice(AppearanceChoice.HairStyle);
        bool scalpPainted = style >= BuzzCut;
        faceTexture.Compose(Current, scalpPainted);
        torsoTexture.Compose(Current, scalpPainted);
    }

    private void ApplySkin()
    {
        Vector4 tint = AppearanceHeadTexture.SkinTint(Current);
        for (int i = 0; i < skinParts.Length; i++)
        {
            switch (skinParts[i])
            {
                case "Face": SetPart(skin, i, faceTexture.Texture, Vector4.one, .38f); break;
                case "Torso": SetPart(skin, i, torsoTexture.Texture, Vector4.one, .38f); break;
                case "Arms": SetPart(skin, i, assets.skinArms, tint, .38f); break;
                case "Legs": SetPart(skin, i, assets.skinLegs, tint, .38f); break;
                case "EyeSocket": SetPart(skin, i, null, tint * .35f, .3f); break;
                case "Pupils":
                    Color eye = AppearanceOptions.EyeColors[Current.GetChoice(AppearanceChoice.EyeColor)];
                    SetPart(skin, i, assets.iris, eye.linear * 1.8f, .1f);
                    break;
            }
        }
    }

    private void ApplyHair()
    {
        if (hairRenderer == null)
            return;

        int style = Current.GetChoice(AppearanceChoice.HairStyle);
        Mesh mesh = assets.hairMeshes != null && style < assets.hairMeshes.Length ? assets.hairMeshes[style] : null;
        hairFilter.sharedMesh = mesh != null
            ? hairSculpt.Show(FaceSculptSurface.For(mesh, null, -1), Current.Sculpt)
            : null;
        hairRenderer.enabled = mesh != null;
        SetPart(hairRenderer, 0, null,
            AppearanceOptions.HairColors[Current.GetChoice(AppearanceChoice.HairColor)].linear, .15f);
    }

    /// <summary>재질을 복제하지 않고 이 캐릭터의 한 부위만 바꾼다. 색은 이미 선형이므로 벡터로 넣는다.</summary>
    private void SetPart(Renderer target, int index, Texture map, Vector4 linearColor, float smoothness)
    {
        block.Clear();
        if (map != null)
            block.SetTexture(BaseMap, map);
        linearColor.w = 1f;
        block.SetVector(BaseColor, linearColor);
        block.SetFloat(Smoothness, smoothness);
        target.SetPropertyBlock(block, index);
    }
}
