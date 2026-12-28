using System;
using System.IO;
using UnityEngine;

/// <summary>
/// 보면서 맞출 사진 한 장. 메모리에만 두며 저장하거나 보내지 않고, 커스터마이징 화면을 나가면 지운다.
/// </summary>
internal sealed class ReferencePhoto : IDisposable
{
    private const long MaxFileBytes = 40 * 1024 * 1024;

    public Texture2D Texture { get; private set; }
    /// <summary>휴대폰 사진이 누워 있을 때를 위한 90도 단위 회전.</summary>
    public int QuarterTurns { get; private set; }

    /// <returns>실패한 이유. 성공하거나 취소하면 null.</returns>
    public string Choose()
    {
        string path = WindowsImageDialog.Open("보면서 맞출 사진 고르기");
        return path == null ? null : Load(path);
    }

    public string Load(string path)
    {
        byte[] data;
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes)
                return "사진이 너무 커요. 40MB보다 작은 사진을 골라 주세요.";
            data = File.ReadAllBytes(path);
        }
        catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
        {
            return "사진 파일을 열 수 없어요.";
        }

        var loaded = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
        if (!loaded.LoadImage(data, true))
        {
            Release(loaded);
            return "JPG나 PNG 사진만 볼 수 있어요.";
        }
        Dispose();
        loaded.wrapMode = TextureWrapMode.Clamp;
        Texture = loaded;
        return null;
    }

    public void Turn() => QuarterTurns = (QuarterTurns + 1) % 4;

    public void Dispose()
    {
        if (Texture != null)
            Release(Texture);
        Texture = null;
        QuarterTurns = 0;
    }

    private static void Release(Texture2D texture)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(texture);
        else UnityEngine.Object.DestroyImmediate(texture);
    }
}
