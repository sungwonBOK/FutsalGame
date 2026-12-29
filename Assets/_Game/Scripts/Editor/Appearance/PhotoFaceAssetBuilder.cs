using System;
using Unity.InferenceEngine;
using UnityEditor;
using UnityEngine;

/// <summary>기본 얼굴과 머리 스타일을 정면에서 찍어, 사진과 비교할 기준값을 만든다. 모델이나 머리 스타일이 바뀌면 다시 실행한다.</summary>
public static class PhotoFaceAssetBuilder
{
    private const string Models = "Assets/_Game/Characters/PhotoFace/";
    private const string AssetPath = "Assets/_Game/Resources/" + PhotoFaceAssets.ResourcePath + ".asset";

    [MenuItem("Tools/Futsal/Appearance/Build Photo Face Assets")]
    public static void Build()
    {
        var appearanceAssets = Resources.Load<AppearanceAssets>(AppearanceAssets.ResourcePath);
        var assets = AssetDatabase.LoadAssetAtPath<PhotoFaceAssets>(AssetPath);
        if (assets == null)
        {
            assets = ScriptableObject.CreateInstance<PhotoFaceAssets>();
            AssetDatabase.CreateAsset(assets, AssetPath);
        }
        assets.faceDetector = AssetDatabase.LoadAssetAtPath<ModelAsset>(Models + "face_detector.tflite");
        assets.faceLandmarks = AssetDatabase.LoadAssetAtPath<ModelAsset>(Models + "face_landmarks_detector.tflite");
        assets.photoParts = AssetDatabase.LoadAssetAtPath<ModelAsset>(Models + "selfie_multiclass_256x256.tflite");

        using var studio = new PhotoStudio(appearanceAssets.previewPrefab);
        using var reader = new PhotoFaceReader(assets.faceDetector, assets.faceLandmarks, assets.photoParts);
        studio.Show(Plain(0, 1));
        PhotoFace face = reader.Read(studio.Shoot());
        if (face == null)
            throw new InvalidOperationException("기본 얼굴을 인식하지 못했습니다.");
        Measure(assets, studio, face);
        assets.hairSilhouettes = ReadHair(studio, new PhotoFaceFit(assets).Align(face));
        EditorUtility.SetDirty(assets);
        AssetDatabase.SaveAssets();
    }

    private static void Measure(PhotoFaceAssets assets, PhotoStudio studio, PhotoFace face)
    {
        const int surfaceCount = 468; // 그 뒤의 점은 눈동자라 얼굴 모양에 쓰지 않는다
        var read = new Vector3[surfaceCount];
        assets.rest = new Vector3[surfaceCount];
        var found = new float[surfaceCount];
        for (int i = 0; i < surfaceCount; i++)
        {
            read[i] = PhotoFaceFit.ToHead(face.Landmarks[i]);
            if (!studio.TryPick(face.Landmarks[i], out FaceGrab grab) || grab.OnEye)
                continue;
            assets.rest[i] = grab.Rest;
            found[i] = 1f;
        }
        PhotoAlignment alignment = PhotoAlignment.Between(read, assets.rest, found);
        assets.measured = Array.ConvertAll(read, alignment.Apply);

        assets.weights = new float[surfaceCount];
        for (int i = 0; i < surfaceCount; i++)
        {
            int crowd = 0;
            for (int other = 0; other < surfaceCount; other++)
                if (found[other] > 0f && (assets.measured[other] - assets.measured[i]).sqrMagnitude < .008f * .008f)
                    crowd++;
            // 눈과 입에 몰려 있는 점들이 얼굴형보다 세지지 않게 나눈다.
            assets.weights[i] = found[i] / Mathf.Max(1, crowd);
        }
    }

    /// <summary>머리색만 바꾼 두 사진에서 달라진 곳이 머리카락이다. 함께 물드는 눈썹은 민머리 사진으로 뺀다.</summary>
    private static byte[] ReadHair(PhotoStudio studio, PhotoAlignment alignment)
    {
        int styles = HairStyles.All.Length;
        var result = new byte[styles * HairSilhouette.CellCount];
        Func<Vector2, bool> brows = Tinted(studio, 0);
        for (int style = 1; style < styles; style++)
        {
            Func<Vector2, bool> tinted = Tinted(studio, style);
            HairSilhouette.Read(alignment, position => tinted(position) && !brows(position))
                .CopyTo(result, style * HairSilhouette.CellCount);
        }
        return result;
    }

    private static Func<Vector2, bool> Tinted(PhotoStudio studio, int style)
    {
        const int red = 10, blue = 11;
        studio.Show(Plain(style, red));
        PhotoPixels first = studio.Shoot();
        studio.Show(Plain(style, blue));
        PhotoPixels second = studio.Shoot();
        return position =>
        {
            Color change = first.Sample(position) - second.Sample(position);
            return Mathf.Abs(change.r) + Mathf.Abs(change.g) + Mathf.Abs(change.b) > .12f;
        };
    }

    private static CharacterAppearance Plain(int hairStyle, int hairColor)
    {
        CharacterAppearance appearance = AppearancePresets.CreateDefault();
        appearance.SetChoice(AppearanceChoice.HairStyle, hairStyle);
        appearance.SetChoice(AppearanceChoice.HairColor, hairColor);
        return appearance;
    }
}
