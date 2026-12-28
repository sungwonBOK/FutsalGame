using UnityEngine;

/// <summary>외형 표현에 쓰는 메시·텍스처·재질 묶음. 메뉴 Tools/Futsal/Appearance/Build Assets가 만든다.</summary>
public sealed class AppearanceAssets : ScriptableObject
{
    public const string ResourcePath = "Pregame/AppearanceAssets";

    [Header("미리보기")]
    public GameObject previewPrefab;

    [Header("피부 (피부색을 뺀 중립 텍스처)")]
    public Shader headComposeShader;
    public Texture2D skinFace;
    public Texture2D skinTorso;
    public Texture2D skinArms;
    public Texture2D skinLegs;
    public Texture2D faceHairMask;
    public Texture2D faceBrowMask;
    public Texture2D torsoHairMask;
    [Tooltip("r 주름, g 주근깨, b 눈가, a 입술")]
    public Texture2D faceDetailMask;

    [Header("눈")]
    public Texture2D iris;

    [Header("머리 (AppearanceOptions.HairStyles 순서, 메시가 없는 스타일은 비움)")]
    public Mesh[] hairMeshes;
    public Material hair;

    [Header("유니폼")]
    public Texture2D shirtBlue;
    public Texture2D shirtRed;
}
