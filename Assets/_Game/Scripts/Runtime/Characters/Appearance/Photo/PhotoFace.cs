using UnityEngine;

/// <summary>사진에서 찾은 얼굴 하나. 이 값은 메모리에만 두고 저장하거나 보내지 않는다.</summary>
public sealed class PhotoFace
{
    public const int LandmarkCount = 478;
    public const int PartResolution = 256;

    public readonly PhotoPixels Photo;
    /// <summary>얼굴 표면의 점들. x, y는 사진 픽셀이고 z는 같은 단위의 깊이(카메라에 가까울수록 작다).</summary>
    public readonly Vector3[] Landmarks;

    private readonly PhotoCrop partCrop;
    private readonly PhotoPart[] parts;

    public PhotoFace(PhotoPixels photo, Vector3[] landmarks, PhotoCrop partCrop, PhotoPart[] parts)
    {
        Photo = photo;
        Landmarks = landmarks;
        this.partCrop = partCrop;
        this.parts = parts;
    }

    /// <summary>얼굴이 바로 서도록 사진을 시계 방향으로 돌릴 90도 단위 횟수(0~3).</summary>
    public int TurnsToUpright
    {
        get
        {
            const int rightEye = 33, leftEye = 263;
            Vector2 eyes = Landmarks[leftEye] - Landmarks[rightEye];
            return (Mathf.RoundToInt(-Mathf.Atan2(eyes.y, eyes.x) / (Mathf.PI * .5f)) + 4) % 4;
        }
    }

    public PhotoPart PartAt(Vector2 photoPosition)
    {
        Vector2 unit = partCrop.ToUnit(photoPosition) * PartResolution;
        int x = Mathf.FloorToInt(unit.x), y = Mathf.FloorToInt(unit.y);
        bool inside = x >= 0 && y >= 0 && x < PartResolution && y < PartResolution
            && photoPosition.x >= 0f && photoPosition.y >= 0f && photoPosition.x < Photo.Width && photoPosition.y < Photo.Height;
        return inside ? parts[y * PartResolution + x] : PhotoPart.Background;
    }
}

/// <summary>영역 구분 모델의 분류. 순서는 모델 출력과 같다.</summary>
public enum PhotoPart : byte { Background, Hair, BodySkin, FaceSkin, Clothes, Other }
