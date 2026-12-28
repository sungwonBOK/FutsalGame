using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>커스터마이징 화면에 보여줄 캐릭터를 경기장에서 떨어진 곳에 세우고 텍스처로 촬영한다.</summary>
public sealed class AppearancePreviewStage : IDisposable
{
    private static readonly Vector3 Origin = new Vector3(0f, -500f, 0f);

    private readonly GameObject root;
    private readonly Transform turntable;
    private readonly Camera camera;
    private readonly CharacterAppearanceView view;
    private readonly RenderTexture texture;
    private readonly List<RenderTexture> captures = new List<RenderTexture>();
    private float yaw = 18f;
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
        view.SetTeamKit(true);
        foreach (Animator animator in model.GetComponentsInChildren<Animator>())
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        AddLight("Key", new Vector3(1.6f, 2.6f, 2.2f), 5.5f);
        AddLight("Fill", new Vector3(-2f, 1.6f, 1.8f), 3f);

        texture = new RenderTexture(width, height, 24) { antiAliasing = 4, name = "Appearance Preview" };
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

    public void Turn(float degrees)
    {
        yaw = Mathf.Repeat(yaw + degrees, 360f);
        Frame();
    }

    public void Zoom(float amount)
    {
        zoom = Mathf.Clamp(zoom - amount, 0.7f, 1.3f);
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
        float height = Mathf.Lerp(0.93f, head.y + 0.05f, t);
        float distance = Mathf.Lerp(5f, 1.05f, t) * zoom;
        camera.transform.localPosition = new Vector3(head.x * t, height, distance + head.z * t);
        camera.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        turntable.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>고르기 버튼에 쓸 작은 그림을 찍는다. 그림은 이 스테이지와 함께 사라진다.</summary>
    public Texture Capture(CharacterAppearance appearance, bool face, int width, int height)
    {
        var picture = new RenderTexture(width, height, 24) { antiAliasing = 4, name = "Appearance Choice" };
        captures.Add(picture);
        CharacterAppearance shown = view.Current;
        (float focus, float zoom, float yaw) before = (focus, zoom, yaw);
        SkinnedMeshRenderer[] renderers = view.GetComponentsInChildren<SkinnedMeshRenderer>();
        // 한 프레임에 여러 얼굴을 찍으므로 촬영할 때마다 뼈 변형을 다시 계산하게 한다.
        foreach (SkinnedMeshRenderer renderer in renderers) renderer.forceMatrixRecalculationPerRender = true;

        view.Apply(appearance);
        (focus, zoom, yaw) = (face ? 1f : 0f, face ? 0.85f : 1f, 14f);
        Frame();
        camera.targetTexture = picture;
        camera.Render();

        camera.targetTexture = texture;
        (focus, zoom, yaw) = before;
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
