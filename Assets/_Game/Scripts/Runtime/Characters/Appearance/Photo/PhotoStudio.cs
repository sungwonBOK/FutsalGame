using System;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// 캐릭터 얼굴을 증명사진처럼 찍는 임시 촬영장. 사진 속 얼굴과 같은 방법으로 다시 읽어
/// 둘의 차이를 재는 데 쓴다. 게임 화면에는 보이지 않는 먼 곳에 만든다.
/// </summary>
public sealed class PhotoStudio : IDisposable
{
    private const int Width = 640, Height = 760;
    private const float Distance = 1.2f, MiddleOfFace = .06f;
    private static readonly Vector3 DefaultOrigin = new Vector3(0f, -540f, 0f);

    private readonly GameObject root;
    private readonly CharacterAppearanceView view;
    private readonly Camera camera;
    private readonly RenderTexture target;

    public PhotoStudio(GameObject prefab) : this(prefab, DefaultOrigin, new Color(.55f, .6f, .62f)) { }

    /// <param name="origin">다른 촬영장과 겹치지 않는 자리.</param>
    public PhotoStudio(GameObject prefab, Vector3 origin, Color background)
    {
        root = new GameObject("Photo Studio") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = origin;
        view = Object.Instantiate(prefab, root.transform).GetComponent<CharacterAppearanceView>();
        foreach (SkinnedMeshRenderer renderer in view.GetComponentsInChildren<SkinnedMeshRenderer>())
            renderer.forceMatrixRecalculationPerRender = true;
        AddLight(new Vector3(1.6f, 2.6f, 2.2f), 5.5f);
        AddLight(new Vector3(-2f, 1.6f, 1.8f), 3f);

        target = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
        camera = new GameObject("Camera").AddComponent<Camera>();
        camera.transform.SetParent(root.transform, false);
        camera.enabled = false;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = background;
        camera.nearClipPlane = .05f;
        camera.farClipPlane = 12f;
        camera.fieldOfView = 24f;
        camera.targetTexture = target;
    }

    public void Show(CharacterAppearance appearance) => Show(appearance, Quaternion.identity);

    /// <param name="turn">정면에서 카메라를 머리 둘레로 돌린 각도. 사진 속 고개 각도와 맞춘다.</param>
    /// <param name="distance">얼굴 가운데에서 카메라까지의 거리.</param>
    /// <param name="height">화면 가운데에 둘 높이(머리 뼈 기준).</param>
    public void Show(CharacterAppearance appearance, Quaternion turn, float distance = Distance, float height = MiddleOfFace)
    {
        view.Apply(appearance);
        Transform head = view.Head;
        var middle = new Vector3(0f, height, 0f);
        Vector3 toward = turn * Vector3.forward;
        camera.transform.SetPositionAndRotation(head.TransformPoint(middle + toward * distance),
            Quaternion.LookRotation(-head.TransformDirection(toward), head.TransformDirection(turn * Vector3.up)));
    }

    public PhotoPixels Shoot()
    {
        camera.Render();
        return PhotoPixels.Read(target, 0);
    }

    /// <summary>읽지 않고 보여주기만 할 그림을 찍는다.</summary>
    public void ShootInto(RenderTexture picture)
    {
        camera.targetTexture = picture;
        camera.Render();
        camera.targetTexture = target;
    }

    public bool TryPick(Vector2 photo, out FaceGrab grab) =>
        view.TryGrabFace(camera.ViewportPointToRay(new Vector3(photo.x / Width, 1f - photo.y / Height)), out grab);

    private void AddLight(Vector3 position, float intensity)
    {
        var light = new GameObject("Light").AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = position;
        light.type = LightType.Point;
        light.range = 9f;
        light.intensity = intensity;
    }

    public void Dispose()
    {
        camera.targetTexture = null;
        target.Release();
        if (Application.isPlaying) Object.Destroy(root);
        else Object.DestroyImmediate(root);
    }
}
