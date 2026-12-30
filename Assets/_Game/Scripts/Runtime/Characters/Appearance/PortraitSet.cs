using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

/// <summary>
/// 캐릭터를 보여주는 화면이 함께 쓰는 촬영장. 조명과 화면 보정을 따로 가져, 어느 경기장에서 열어도 같은 모습으로 보인다.
/// </summary>
public sealed class PortraitSet : IDisposable
{
    /// <summary>경기장의 빛이 닿지 않고, 촬영장의 빛이 경기장에 닿지 않게 나누는 렌더링 레이어.</summary>
    private const uint Layer = 1u << 7;
    private const float BackdropDistance = 11f;
    /// <summary>색 보정과 빛 번짐. 빌드에서 빠지지 않도록 에셋으로 둔다.</summary>
    public const string LookPath = "Pregame/PortraitLook";
    private static readonly int Aspect = Shader.PropertyToID("_Aspect");

    private readonly Material backdrop;

    /// <param name="root">캐릭터의 발밑. 캐릭터는 +z를 바라본다.</param>
    /// <param name="scenery">배경과 바닥까지 놓을 때의 재질. 없으면 카메라의 배경색만 쓴다.</param>
    public PortraitSet(Transform root, Camera camera, AppearanceAssets scenery = null)
    {
        // 앞 위쪽의 따뜻한 주조명이 얼굴에 그늘을 만들고, 뒤쪽 두 빛이 윤곽을 따라 테두리를 그린다.
        AddLight(root, "Key", new Vector3(1.95f, 2.65f, 1.75f), new Vector3(0f, 1.35f, 0f), 8.2f, new Color(1f, .90f, .78f), true);
        AddLight(root, "Fill", new Vector3(-2.1f, 1.55f, 1.9f), new Vector3(0f, 1.2f, 0f), 2.6f, new Color(.74f, .86f, 1f), false);
        AddLight(root, "Rim cool", new Vector3(-1.5f, 2.35f, -1.7f), new Vector3(0f, 1.3f, 0f), 12f, new Color(.42f, .84f, 1f), true);
        AddLight(root, "Rim warm", new Vector3(1.75f, 1.9f, -1.5f), new Vector3(0f, 1.2f, 0f), 13f, new Color(1f, .62f, .34f), false);

        // 이 카메라가 있는 자리에서만 듣는 보정이라 경기 화면에는 영향이 없다.
        var zone = new GameObject("Look").AddComponent<Volume>();
        zone.transform.SetParent(root, false);
        var box = zone.gameObject.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = Vector3.one * 24f;
        zone.isGlobal = false;
        zone.priority = 1000f;
        zone.sharedProfile = Resources.Load<VolumeProfile>(LookPath);
        UniversalAdditionalCameraData look = camera.GetUniversalAdditionalCameraData();
        look.renderPostProcessing = true;
        look.volumeLayerMask = 1;
        look.volumeTrigger = camera.transform;

        if (scenery == null || scenery.portraitBackdrop == null || scenery.portraitFloor == null)
            return;
        backdrop = new Material(scenery.portraitBackdrop) { hideFlags = HideFlags.HideAndDontSave };
        float height = 2.02f * BackdropDistance * Mathf.Tan(camera.fieldOfView * .5f * Mathf.Deg2Rad);
        backdrop.SetFloat(Aspect, camera.aspect);
        Transform wall = Quad("Backdrop", camera.transform, backdrop);
        wall.localPosition = new Vector3(0f, 0f, BackdropDistance);
        wall.localScale = new Vector3(height * camera.aspect, height, 1f);
        Transform floor = Quad("Floor", root, scenery.portraitFloor);
        floor.localRotation = Quaternion.Euler(90f, 0f, 0f);
        floor.localScale = Vector3.one * 5f;
        floor.GetComponent<Renderer>().renderingLayerMask = Layer;
    }

    /// <summary>촬영장의 빛만 받게 한다. 머리카락까지 만들어진 뒤에 부른다.</summary>
    public static void Admit(GameObject model)
    {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            renderer.renderingLayerMask = Layer;
    }

    private static void AddLight(Transform root, string name, Vector3 position, Vector3 aim, float intensity, Color color, bool shadows)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.transform.SetParent(root, false);
        light.transform.localPosition = position;
        light.transform.localRotation = Quaternion.LookRotation(aim - position);
        light.type = LightType.Spot;
        light.spotAngle = 75f;
        light.innerSpotAngle = 60f;
        light.range = 9f;
        light.intensity = intensity;
        light.color = color;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        light.shadowNearPlane = .5f;
        UniversalAdditionalLightData data = light.GetUniversalAdditionalLightData();
        data.renderingLayers = Layer;
        if (Application.isPlaying) // 편집 중에는 바꿀 수 없는 값이다
            data.additionalLightsShadowResolutionTier = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
    }

    private static Transform Quad(string name, Transform parent, Material material)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        quad.transform.SetParent(parent, false);
        Release(quad.GetComponent<Collider>());
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return quad.transform;
    }

    public void Dispose()
    {
        if (backdrop != null)
            Release(backdrop);
    }

    private static void Release(Object item)
    {
        if (Application.isPlaying) Object.Destroy(item);
        else Object.DestroyImmediate(item);
    }
}
