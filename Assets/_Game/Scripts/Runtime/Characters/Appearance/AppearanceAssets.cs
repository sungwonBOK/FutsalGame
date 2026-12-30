using UnityEngine;

/// <summary>외형 표현에 쓰는 메시·텍스처·재질 묶음. 메뉴 Tools/Futsal/Appearance/Build Assets가 만든다.</summary>
public sealed class AppearanceAssets : ScriptableObject
{
    public const string ResourcePath = "Pregame/AppearanceAssets";

    [Header("미리보기")]
    public GameObject previewPrefab;

    [Tooltip("미리보기 뒤의 경기장 배경과 발밑 바닥.")]
    public Material portraitBackdrop;
    public Material portraitFloor;

    [Header("피부 (피부색을 뺀 중립 텍스처)")]
    public Shader headComposeShader;
    public Texture2D skinFace;
    public Texture2D skinTorso;
    public Texture2D skinArms;
    public Texture2D skinLegs;
    public Texture2D faceHairMask;
    public Texture2D faceBrowMask;
    public Texture2D faceBrowMaskMore;
    public Texture2D torsoHairMask;
    [Tooltip("r 주름, g 주근깨, b 눈가, a 입술")]
    public Texture2D faceDetailMask;
    [Tooltip("r 높이, g 주름 높이, b 그늘, a 윤기")]
    public Texture2D faceRelief;

    [Header("눈")]
    public Texture2D iris;

    [Header("머리와 수염 (모양은 HairStyles·BeardStyles의 값으로 실행 중에 만든다)")]
    [Tooltip("털이 나는 자리. 실행 중에 읽으므로 Read/Write가 켜져 있어야 한다.")]
    public Texture2D scalpMap;
    public Texture2D torsoScalpMap;
    public Texture2D beardMap;
    public Material hair;
    public Texture2D hairStrands;
    public Texture2D hairCurls;

    [Header("유니폼 (팀 색은 TeamKit이 입힌다)")]
    public Texture2D kitShirt;
    public Texture2D kitShorts;
    public Texture2D kitSocks;
}
