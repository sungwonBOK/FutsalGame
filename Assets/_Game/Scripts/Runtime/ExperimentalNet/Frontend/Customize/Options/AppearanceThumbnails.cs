using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 고르기 버튼에 넣을 작은 그림을 찍는다. 수십 장을 한꺼번에 찍으면 화면이 멈추므로 한 프레임에 한 장씩 채우고,
/// 같은 그림은 다시 찍지 않는다. 화면을 닫을 때 함께 정리한다.
/// </summary>
internal sealed class AppearanceThumbnails : IDisposable
{
    public enum Shot { Hair, Face, Beard, Brows }

    private const int Width = 160, Height = 190, MostPictures = 260;
    private static readonly Vector3 Origin = new Vector3(0f, -580f, 0f);

    private readonly struct Order
    {
        public readonly string Key;
        public readonly RawImage Image;
        public readonly CharacterAppearance Appearance;
        public readonly Shot Shot;

        public Order(string key, RawImage image, CharacterAppearance appearance, Shot shot)
        {
            Key = key;
            Image = image;
            Appearance = appearance;
            Shot = shot;
        }
    }

    private readonly GameObject prefab;
    private readonly Dictionary<string, RenderTexture> pictures = new Dictionary<string, RenderTexture>();
    private readonly Queue<Order> orders = new Queue<Order>();
    private PhotoStudio studio;

    public AppearanceThumbnails(GameObject prefab) => this.prefab = prefab;

    /// <param name="key">같은 모습이면 같은 값. 이미 찍은 그림이 있으면 바로 보여준다.</param>
    public void Show(string key, RawImage image, CharacterAppearance appearance, Shot shot)
    {
        if (pictures.TryGetValue(key, out RenderTexture picture))
        {
            image.texture = picture;
            image.color = Color.white;
            return;
        }
        image.color = PregameControls.Surface;
        orders.Enqueue(new Order(key, image, appearance, shot));
    }

    /// <summary>다른 탭으로 옮겨 필요 없어진 그림은 찍지 않는다.</summary>
    public void CancelPending()
    {
        orders.Clear();
        if (pictures.Count < MostPictures)
            return;
        foreach (RenderTexture picture in pictures.Values)
            Release(picture);
        pictures.Clear();
    }

    /// <summary>매 프레임 부른다.</summary>
    public void Tick()
    {
        while (orders.Count > 0)
        {
            Order order = orders.Dequeue();
            if (order.Image == null)
                continue;
            if (!pictures.ContainsKey(order.Key))
                pictures[order.Key] = Shoot(order.Appearance, order.Shot);
            order.Image.texture = pictures[order.Key];
            order.Image.color = Color.white;
            return;
        }
    }

    private RenderTexture Shoot(CharacterAppearance appearance, Shot shot)
    {
        studio ??= PhotoStudio.ForPortraits(prefab, Origin, new Color32(26, 52, 62, 255));
        var picture = new RenderTexture(Width, Height, 24, AppearancePreviewStage.Opaque) { antiAliasing = 4, name = "Appearance Option" };
        (float yaw, float distance, float height) = shot switch
        {
            Shot.Hair => (32f, 1.02f, .055f),
            Shot.Beard => (24f, .56f, -.005f),
            Shot.Brows => (0f, .36f, .075f),
            _ => (14f, .82f, .055f)
        };
        studio.Show(appearance, Quaternion.Euler(0f, yaw, 0f), distance, height);
        studio.ShootInto(picture);
        return picture;
    }

    public void Dispose()
    {
        orders.Clear();
        foreach (RenderTexture picture in pictures.Values)
            Release(picture);
        pictures.Clear();
        studio?.Dispose();
        studio = null;
    }

    private static void Release(RenderTexture picture)
    {
        picture.Release();
        UnityEngine.Object.Destroy(picture);
    }
}
