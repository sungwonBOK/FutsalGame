using UnityEngine;

/// <summary>사진에서 얼굴 인식 모델에 넣을 기울어진 정사각형. 모델 좌표와 사진 좌표를 오간다.</summary>
public readonly struct PhotoCrop
{
    private readonly Vector2 center, right;
    public readonly float Size;

    /// <param name="angle">사진에서 본 기울기(라디안, 시계 방향이 양수).</param>
    public PhotoCrop(Vector2 center, float size, float angle)
    {
        this.center = center;
        Size = size;
        right = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
    }

    /// <param name="unit">정사각형의 왼쪽 위가 (0,0), 오른쪽 아래가 (1,1).</param>
    public Vector2 ToPhoto(Vector2 unit)
    {
        Vector2 local = (unit - new Vector2(.5f, .5f)) * Size;
        return center + right * local.x + new Vector2(-right.y, right.x) * local.y;
    }

    public Vector2 ToUnit(Vector2 photo)
    {
        Vector2 local = photo - center;
        return new Vector2(Vector2.Dot(local, right), Vector2.Dot(local, new Vector2(-right.y, right.x))) / Size
            + new Vector2(.5f, .5f);
    }

    /// <summary>모델이 받는 RGB 값(NHWC)으로 읽는다. 많이 줄일 때는 칸마다 여러 곳을 평균한다.</summary>
    public float[] Read(PhotoPixels photo, int resolution, float low, float high)
    {
        var values = new float[resolution * resolution * 3];
        int samples = Mathf.Clamp(Mathf.CeilToInt(Size / resolution), 1, 6);
        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                Color sum = Color.clear;
                for (int sy = 0; sy < samples; sy++)
                    for (int sx = 0; sx < samples; sx++)
                        sum += photo.Sample(ToPhoto(new Vector2(x + (sx + .5f) / samples, y + (sy + .5f) / samples) / resolution));
                sum /= samples * samples;
                int i = (y * resolution + x) * 3;
                for (int channel = 0; channel < 3; channel++)
                    values[i + channel] = Mathf.Lerp(low, high, sum[channel]);
            }
        return values;
    }
}
