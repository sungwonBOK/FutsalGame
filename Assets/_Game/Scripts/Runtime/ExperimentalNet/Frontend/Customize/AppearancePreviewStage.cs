using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>커스터마이징 화면에 보여줄 캐릭터를 경기장에서 떨어진 곳에 세우고 텍스처로 촬영한다.</summary>
public sealed class AppearancePreviewStage : IDisposable
{
    /// <summary>머리카락 가장자리의 투명도가 그림에 남아 뒤가 비치지 않도록 알파가 없는 형식을 쓴다.</summary>
    public const RenderTextureFormat Opaque = RenderTextureFormat.RGB111110Float;
    private const float FaceDistance = 1.05f;
    private static readonly Vector3 Origin = new Vector3(0f, -500f, 0f);

    private readonly GameObject root;
    private readonly Transform turntable;
    private readonly Camera camera;
    private readonly CharacterAppearanceView view;
    private readonly RenderTexture texture;
    private readonly List<RenderTexture> captures = new List<RenderTexture>();
    private readonly Animator[] animators;
    private float yaw = 18f;
    private float pitch;
    private float zoom = 1f;
    private float focus;
    private float targetFocus;

    public Texture Texture => texture;

    public AppearancePreviewStage(GameObject prefab, int width, int height)
    {
        root = new GameObject("Appearance Preview Stage");
        root.transform.position = Origin;
        turntable = new GameObject("Turntable").transform;
        turntable.SetParent(root.transform, false);
        GameObject model = UnityEngine.Object.Instantiate(prefab, turntable);
        // 프리팹 안의 모델은 게임 캡슐에 맞춰 0.11m 내려가 있으므로 발이 바닥에 오게 올린다.
        model.transform.localPosition = new Vector3(0f, 0.11f, 0f);
        view = model.GetComponent<CharacterAppearanceView>();
        view.UseCloseUpDetail();
        view.SetTeamKit(true);
        animators = model.GetComponentsInChildren<Animator>();
        foreach (Animator animator in animators)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        AddLight("Key", new Vector3(1.6f, 2.6f, 2.2f), 5.5f);
        AddLight("Fill", new Vector3(-2f, 1.6f, 1.8f), 3f);

        texture = new RenderTexture(width, height, 24, Opaque) { antiAliasing = 4, name = "Appearance Preview" };
        camera = new GameObject("Preview Camera").AddComponent<Camera>();
        camera.transform.SetParent(root.transform, false);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(22, 39, 46, 255);
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 12f;
        camera.fieldOfView = 24f;
        camera.targetTexture = texture;
        Frame();
    }

    public void Show(CharacterAppearance appearance) => view.Apply(appearance);

    public void FocusOnFace(bool face) => targetFocus = face ? 1f : 0f;

    /// <summary>얼굴을 잡는 동안 대기 동작에 밀리지 않도록 자세를 멈춘다.</summary>
    public void HoldStill(bool still)
    {
        foreach (Animator animator in animators)
            animator.speed = still ? 0f : 1f;
    }

    /// <param name="point">미리보기의 왼쪽 아래가 (0,0)인 위치.</param>
    public bool TryGrabFace(Vector2 point, out FaceGrab grab) => view.TryGrabFace(camera.ViewportPointToRay(point), out grab);

    /// <summary>잡은 곳에서 point까지 화면과 나란히 끈 거리를 머리 뼈 기준으로 바꾼다.</summary>
    public Vector3 HeadOffset(Vector3 grabbed, Vector2 point)
    {
        float depth = camera.WorldToViewportPoint(grabbed).z;
        Vector3 pulled = camera.ViewportToWorldPoint(new Vector3(point.x, point.y, depth));
        return view.Head.InverseTransformVector(pulled - grabbed);
    }

    /// <summary>얼굴 거리에서 길이(m)가 미리보기 높이의 몇 배로 보이는지.</summary>
    public float ShareOfHeight(float length) =>
        length / (2f * FaceDistance * zoom * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad));

    public void LookFrom(float degrees)
    {
        yaw = degrees;
        pitch = 0f;
        Frame();
    }

    public void Tilt(float degrees)
    {
        pitch = Mathf.Clamp(pitch + degrees, -35f, 35f);
        Frame();
    }

    public void Turn(float degrees)
    {
        yaw = Mathf.Repeat(yaw + degrees, 360f);
        Frame();
    }

    public void Zoom(float amount)
    {
        zoom = Mathf.Clamp(zoom - amount, 0.4f, 1.3f);
        Frame();
    }

    public void Tick(float deltaTime)
    {
        focus = Mathf.MoveTowards(focus, targetFocus, deltaTime * 3.5f);
        Frame();
    }

    private void Frame()
    {
        float t = Mathf.SmoothStep(0f, 1f, focus);
        // 대기 동작으로 머리가 흔들려도 얼굴이 화면 가운데에 있도록 머리를 따라간다.
        Vector3 head = root.transform.InverseTransformPoint(view.Head.position);
        var target = new Vector3(head.x * t, Mathf.Lerp(0.93f, head.y + 0.05f, t), head.z * t);
        float distance = Mathf.Lerp(5f, FaceDistance, t) * zoom;
        Quaternion around = Quaternion.Euler(-pitch * t, 0f, 0f);
        camera.transform.localPosition = target + around * new Vector3(0f, 0f, distance);
        camera.transform.localRotation = around * Quaternion.Euler(0f, 180f, 0f);
        turntable.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>고르기 버튼에 쓸 작은 그림을 찍는다. 그림은 이 스테이지와 함께 사라진다.</summary>
    public Texture Capture(CharacterAppearance appearance, bool face, int width, int height)
    {
        var picture = new RenderTexture(width, height, 24, Opaque) { antiAliasing = 4, name = "Appearance Choice" };
        captures.Add(picture);
        CharacterAppearance shown = view.Current;
        (float focus, float zoom, float yaw, float pitch) before = (focus, zoom, yaw, pitch);
        SkinnedMeshRenderer[] renderers = view.GetComponentsInChildren<SkinnedMeshRenderer>();
        // 한 프레임에 여러 얼굴을 찍으므로 촬영할 때마다 뼈 변형을 다시 계산하게 한다.
        foreach (SkinnedMeshRenderer renderer in renderers) renderer.forceMatrixRecalculationPerRender = true;

        view.Apply(appearance);
        (focus, zoom, yaw, pitch) = (face ? 1f : 0f, face ? 0.85f : 1f, 14f, 0f);
        Frame();
        camera.targetTexture = picture;
        camera.Render();

        camera.targetTexture = texture;
        (focus, zoom, yaw, pitch) = before;
        foreach (SkinnedMeshRenderer renderer in renderers) renderer.forceMatrixRecalculationPerRender = false;
        if (shown != null)
            view.Apply(shown);
        Frame();
        return picture;
    }

    public void ReleaseCapture(Texture picture)
    {
        if (picture is RenderTexture target && captures.Remove(target))
        {
            target.Release();
            UnityEngine.Object.Destroy(target);
        }
    }

    private void AddLight(string name, Vector3 position, float intensity)
    {
        Light light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(root.transform, false);
        light.transform.localPosition = position;
        light.type = LightType.Point;
        light.range = 9f;
        light.intensity = intensity;
    }

    public void Dispose()
    {
        camera.targetTexture = null;
        while (captures.Count > 0)
            ReleaseCapture(captures[0]);
        texture.Release();
        UnityEngine.Object.Destroy(texture);
        root.SetActive(false); // Destroy는 프레임 끝에 처리되므로, 그 사이 다른 미리보기에 찍히지 않게 먼저 숨긴다.
        UnityEngine.Object.Destroy(root);
    }
}
