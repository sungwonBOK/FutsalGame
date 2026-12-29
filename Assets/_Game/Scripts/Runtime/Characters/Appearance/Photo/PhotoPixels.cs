using UnityEngine;

/// <summary>사진의 픽셀. 왼쪽 위가 (0,0)이고 아래로 갈수록 y가 커진다.</summary>
public sealed class PhotoPixels
{
    private const int MaxSide = 1280;

    private readonly Color32[] pixels;

    public int Width { get; }
    public int Height { get; }

    public PhotoPixels(Color32[] topDownPixels, int width, int height)
    {
        pixels = topDownPixels;
        Width = width;
        Height = height;
    }

    /// <summary>텍스처를 시계 방향으로 90도씩 돌려 읽는다. 큰 사진은 줄여서 읽는다.</summary>
    public static PhotoPixels Read(Texture source, int quarterTurns)
    {
        float scale = Mathf.Min(1f, MaxSide / (float)Mathf.Max(source.width, source.height));
        int width = Mathf.Max(1, Mathf.RoundToInt(source.width * scale));
        int height = Mathf.Max(1, Mathf.RoundToInt(source.height * scale));
        RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var copy = new Texture2D(width, height, TextureFormat.RGBA32, false);
        RenderTexture active = RenderTexture.active;
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            return new PhotoPixels(FlipRows(copy.GetPixels32(), width, height), width, height).Turned(quarterTurns);
        }
        finally
        {
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(target);
            if (Application.isPlaying) Object.Destroy(copy);
            else Object.DestroyImmediate(copy);
        }
    }

    public PhotoPixels Turned(int quarterTurns)
    {
        PhotoPixels result = this;
        for (int i = 0; i < quarterTurns % 4; i++)
            result = result.TurnedClockwise();
        return result;
    }

    /// <summary>사진 밖은 검은색이다.</summary>
    public Color Sample(Vector2 position)
    {
        float x = position.x - .5f, y = position.y - .5f;
        int left = Mathf.FloorToInt(x), top = Mathf.FloorToInt(y);
        return Color.Lerp(
            Color.Lerp(Get(left, top), Get(left + 1, top), x - left),
            Color.Lerp(Get(left, top + 1), Get(left + 1, top + 1), x - left), y - top);
    }

    private Color Get(int x, int y) =>
        x < 0 || y < 0 || x >= Width || y >= Height ? Color.black : (Color)pixels[y * Width + x];

    private PhotoPixels TurnedClockwise()
    {
        var turned = new Color32[pixels.Length];
        for (int y = 0; y < Height; y++)
            for (int x = 0; x < Width; x++)
                turned[x * Height + (Height - 1 - y)] = pixels[y * Width + x];
        return new PhotoPixels(turned, Height, Width);
    }

    private static Color32[] FlipRows(Color32[] rows, int width, int height)
    {
        var flipped = new Color32[rows.Length];
        for (int y = 0; y < height; y++)
            System.Array.Copy(rows, y * width, flipped, (height - 1 - y) * width, width);
        return flipped;
    }
}
