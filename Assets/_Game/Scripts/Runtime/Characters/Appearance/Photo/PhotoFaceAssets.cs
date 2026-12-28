using Unity.InferenceEngine;
using UnityEngine;

/// <summary>사진으로 얼굴을 만들 때 쓰는 모델과 기준값. PhotoFaceAssetBuilder가 만든다.</summary>
public sealed class PhotoFaceAssets : ScriptableObject
{
    public const string ResourcePath = "Pregame/PhotoFaceAssets";

    [Header("인식 모델 (Google MediaPipe, Apache License 2.0)")]
    public ModelAsset faceDetector;
    public ModelAsset faceLandmarks;
    public ModelAsset photoParts;

    [Header("기본 얼굴을 같은 모델로 읽은 기준값 (머리 뼈 기준, m)")]
    [Tooltip("모델이 읽은 점")] public Vector3[] measured;
    [Tooltip("그 점이 놓인 실제 표면 위치")] public Vector3[] rest;
    [Tooltip("맞출 때 믿는 정도. 표면에 없는 점은 0")] public float[] weights;

    [Header("정면에서 본 머리 모양 (AppearanceOptions.HairStyles 순서로 HairSilhouette.CellCount칸씩)")]
    public byte[] hairSilhouettes;
}
