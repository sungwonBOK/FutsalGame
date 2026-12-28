using System;
using UnityEngine;

/// <summary>사진 한 장에서 대략 닮은 첫 얼굴을 만든다. 사진과 읽은 값은 저장하거나 보내지 않는다.</summary>
public sealed class PhotoFaceMatcher : IDisposable
{
    private PhotoFaceAssets assets;
    private PhotoFaceReader reader;
    private PhotoFaceFit fit;

    /// <summary>이 빌드에 필요한 에셋이 들어 있는지.</summary>
    public static bool Supported => Resources.Load<PhotoFaceAssets>(PhotoFaceAssets.ResourcePath) != null;

    /// <param name="current">체형과 축구화를 이어받을 지금 외형.</param>
    /// <param name="quarterTurns">사진을 바로 세우는 회전. 누운 사진이면 얼굴을 찾은 방향으로 바꿔 준다.</param>
    /// <returns>얼굴을 찾지 못하면 null.</returns>
    public CharacterAppearance Match(Texture photo, CharacterAppearance current, ref int quarterTurns)
    {
        Prepare();
        PhotoPixels upright = PhotoPixels.Read(photo, quarterTurns);
        for (int extra = 0; extra < 4; extra++)
        {
            PhotoFace face = reader.Read(upright.Turned(extra));
            if (face == null)
                continue;
            quarterTurns = (quarterTurns + extra + face.TurnsToUpright) % 4;
            CharacterAppearance matched = AppearancePresets.CreateDefault();
            PhotoAlignment alignment = fit.Align(face);
            fit.Apply(face, alignment, matched.Sculpt);
            PhotoLook.Apply(face, alignment, assets, matched);
            return AppearancePresets.WithBodyOf(matched, current);
        }
        return null;
    }

    /// <summary>모델은 크기가 커서 처음 쓸 때 연다.</summary>
    private void Prepare()
    {
        if (reader != null)
            return;
        assets = Resources.Load<PhotoFaceAssets>(PhotoFaceAssets.ResourcePath);
        fit = new PhotoFaceFit(assets);
        reader = new PhotoFaceReader(assets.faceDetector, assets.faceLandmarks, assets.photoParts);
    }

    public void Dispose()
    {
        reader?.Dispose();
        reader = null;
    }
}
