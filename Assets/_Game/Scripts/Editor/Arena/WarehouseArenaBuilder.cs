using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Layout = WarehouseArenaLayout;

/// <summary>
/// 기본 구장(창고)의 겉모습을 다시 만든다. 충돌체, 골대, 득점 판정은 건드리지 않는다.
/// 여러 번 실행해도 결과가 같다.
/// </summary>
public static class WarehouseArenaBuilder
{
    public const string ScenePath = "Assets/_Game/Scenes/WarehouseArenaPreview.unity";
    private const string RootName = "Warehouse Arena Art";
    private const string OldLightsName = "Warehouse Court Lighting";
    private const string Folder = WarehouseArenaMaterials.Folder;

    private const string SteelworkPart = "Warehouse Shell - Steel";

    [MenuItem("Tools/Futsal/Arena/Rebuild Warehouse")]
    public static void Rebuild()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath);
        foreach (GameObject old in scene.GetRootGameObjects().Where(o => o.name == RootName || o.name == OldLightsName))
            Object.DestroyImmediate(old);

        var materials = new WarehouseArenaMaterials();
        Transform root = new GameObject(RootName).transform;
        Add(root, "Court", WarehouseArenaGeometry.Court(materials), 1f);
        Add(root, "Markings", WarehouseArenaGeometry.Markings(materials), 0.5f, castShadows: false);
        Add(root, "Shell", WarehouseArenaGeometry.Shell(materials), 0.6f, castShadows: false);
        Add(root, "Steelwork", TakeSteelwork(scene, materials), 0.2f, castShadows: false);
        Add(root, "Frames", WarehouseArenaGeometry.Frames(materials), 0.3f, castShadows: false);
        Add(root, "Lights", WarehouseArenaGeometry.Lights(materials), 0.3f, castShadows: false);
        Add(root, "Fence", WarehouseArenaGeometry.Fence(materials), 0.5f);
        Add(root, "Stand South", WarehouseArenaGeometry.Stands(materials, -1f), 0.35f);
        Add(root, "Stand North", WarehouseArenaGeometry.Stands(materials, 1f), 0.35f);
        AddUnlit(root, "Glass", WarehouseArenaGeometry.Glass(materials));
        AddUnlit(root, "Light Shafts", WarehouseArenaGeometry.Shafts(materials));

        SetUpLights(scene, root);
        SetUpProbes(root);
        SetUpAtmosphere(scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    [MenuItem("Tools/Futsal/Arena/Bake Warehouse Lighting")]
    public static void Bake()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath);
        Lightmapping.lightingSettings = BakeSettings();
        if (!Lightmapping.Bake())
            throw new System.InvalidOperationException("창고 조명 굽기에 실패했습니다.");
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
    }

    /// <summary>메뉴 배경 그림을 지금 경기장 모습으로 다시 찍는다. 씬은 저장하지 않는다.</summary>
    [MenuItem("Tools/Futsal/Arena/Capture Menu Backdrop")]
    public static void CaptureMenuBackdrop()
    {
        const string path = "Assets/_Game/Resources/Pregame/WarehouseBackdrop.jpg";
        const int width = 1920, height = 1080;
        Scene scene = EditorSceneManager.OpenScene(ScenePath);
        foreach (GameObject o in scene.GetRootGameObjects().Where(o => o.name == "Player" || o.name == "Opponent"))
            o.SetActive(false);
        scene.GetRootGameObjects().First(o => o.name == "Ball").transform.position = new Vector3(-3.4f, 0.25f, -10.4f);

        Camera view = scene.GetRootGameObjects().First(o => o.name == "Main Camera").GetComponent<Camera>();
        view.transform.position = new Vector3(-6.5f, 1.25f, -13.2f);
        view.transform.LookAt(new Vector3(14f, 2.9f, 6f));
        view.fieldOfView = 62f;
        var target = new RenderTexture(width, height, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        view.targetTexture = target;
        view.Render();
        RenderTexture.active = target;
        var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
        System.IO.File.WriteAllBytes(path, picture.EncodeToJPG(90));
        RenderTexture.active = null;
        view.targetTexture = null;
        Object.DestroyImmediate(picture);
        Object.DestroyImmediate(target);
        AssetDatabase.ImportAsset(path);
        EditorSceneManager.OpenScene(ScenePath);
    }

    /// <summary>원본 모델은 끄고, 계속 쓰는 철골과 셔터만 질감을 입힐 수 있는 메시로 옮겨 온다.</summary>
    private static ArenaMeshBuilder TakeSteelwork(Scene scene, WarehouseArenaMaterials materials)
    {
        var builder = new ArenaMeshBuilder();
        Transform model = scene.GetRootGameObjects().First(o => o.name == "Arena Geometry").transform.Find("Warehouse Arena");
        foreach (MeshRenderer renderer in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            renderer.enabled = false;
            PrefabUtility.RevertObjectOverride(renderer, InteractionMode.AutomatedAction);
            renderer.enabled = false;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            GameObjectUtility.SetStaticEditorFlags(renderer.gameObject, 0);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer.gameObject);
            if (renderer.name.StartsWith(SteelworkPart))
                builder.Append(renderer.name.Contains("galvanized") ? materials.Shutter : materials.Steel,
                    renderer.GetComponent<MeshFilter>().sharedMesh, renderer.transform.localToWorldMatrix);
        }
        return builder;
    }

    private static MeshRenderer Add(Transform root, string name, ArenaMeshBuilder builder, float lightmapScale, bool castShadows = true)
    {
        MeshRenderer renderer = Create(root, name, builder, true);
        renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        MakeStatic(renderer, lightmapScale);
        return renderer;
    }

    private static void AddUnlit(Transform root, string name, ArenaMeshBuilder builder)
    {
        MeshRenderer renderer = Create(root, name, builder, false);
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
    }

    private static MeshRenderer Create(Transform root, string name, ArenaMeshBuilder builder, bool lightmapped)
    {
        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(root, false);
        string path = Folder + name.Replace(" ", "") + ".asset";
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved == null)
        {
            saved = new Mesh();
            AssetDatabase.CreateAsset(saved, path);
        }
        builder.Fill(saved, lightmapped);
        EditorUtility.SetDirty(saved);
        part.GetComponent<MeshFilter>().sharedMesh = saved;
        var renderer = part.GetComponent<MeshRenderer>();
        renderer.sharedMaterials = builder.Materials;
        return renderer;
    }

    private static void MakeStatic(MeshRenderer renderer, float lightmapScale)
    {
        GameObjectUtility.SetStaticEditorFlags(renderer.gameObject,
            StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
        renderer.receiveGI = ReceiveGI.Lightmaps;
        renderer.scaleInLightmap = lightmapScale;
    }

    private static void SetUpLights(Scene scene, Transform root)
    {
        Light sun = scene.GetRootGameObjects().First(o => o.name == "Directional Light").GetComponent<Light>();
        sun.transform.rotation = Quaternion.Euler(62f, 322f, 0f);
        sun.color = new Color(1f, 0.965f, 0.90f);
        sun.intensity = 2.6f;
        sun.bounceIntensity = 0.75f;
        sun.shadowStrength = 0.9f;
        sun.lightmapBakeType = LightmapBakeType.Mixed;

        foreach (float x in Layout.TrussX)
        {
            var light = new GameObject("Strip Light", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.SetPositionAndRotation(new Vector3(x, 8.75f, 0f), Quaternion.Euler(90f, 0f, 0f));
            light.type = LightType.Rectangle;
            light.areaSize = new Vector2(0.5f, 32f);
            light.color = new Color(1f, 0.96f, 0.89f);
            light.intensity = 1.1f;
            light.range = 40f;
            light.lightmapBakeType = LightmapBakeType.Baked;
        }
    }

    private static void SetUpProbes(Transform root)
    {
        var points = new List<Vector3>();
        for (float x = -35f; x <= 35f; x += 7f)
            for (float z = -17f; z <= 17f; z += 5.6f)
                foreach (float y in new[] { 0.3f, 1.8f, 5f })
                    points.Add(new Vector3(x, y, z));
        var probes = new GameObject("Light Probes", typeof(LightProbeGroup)).GetComponent<LightProbeGroup>();
        probes.transform.SetParent(root, false);
        probes.probePositions = points.ToArray();

        foreach (float x in new[] { -24f, 0f, 24f })
        {
            var probe = new GameObject("Reflection Probe", typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
            probe.transform.SetParent(root, false);
            probe.transform.position = new Vector3(x, 2.2f, 0f);
            probe.mode = ReflectionProbeMode.Baked;
            probe.boxProjection = true;
            probe.resolution = 256;
            probe.hdr = true;
            probe.blendDistance = 6f;
            probe.size = new Vector3(2f * Layout.HallX, 11.4f, 2f * Layout.HallZ);
            probe.center = new Vector3(-x, 5.4f - 2.2f, 0f);
            probe.importance = x == 0f ? 1 : 0;
        }
    }

    private static void SetUpAtmosphere(Scene scene)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.30f, 0.36f, 0.46f);
        RenderSettings.ambientEquatorColor = new Color(0.24f, 0.27f, 0.34f);
        RenderSettings.ambientGroundColor = new Color(0.14f, 0.17f, 0.20f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.55f, 0.68f, 0.82f);
        RenderSettings.fogStartDistance = 40f;
        RenderSettings.fogEndDistance = 600f;

        string path = Folder + "WarehouseVolume.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        Override<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
        var bloom = Override<Bloom>(profile);
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(0.45f);
        bloom.scatter.Override(0.62f);
        bloom.highQualityFiltering.Override(true);
        var color = Override<ColorAdjustments>(profile);
        color.postExposure.Override(0.1f);
        color.contrast.Override(20f);
        color.saturation.Override(14f);
        Override<Vignette>(profile).intensity.Override(0.16f);

        Volume volume = scene.GetRootGameObjects().First(o => o.name == "Global Volume").GetComponent<Volume>();
        volume.sharedProfile = profile;

        // 가는 창틀과 유리 펜스가 깜빡이지 않게 한다.
        var view = scene.GetRootGameObjects().First(o => o.name == "Main Camera").GetComponent<UniversalAdditionalCameraData>();
        view.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        view.antialiasingQuality = AntialiasingQuality.Medium;
    }

    private static T Override<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T component = profile.Add<T>();
        component.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(component, profile);
        return component;
    }

    private static LightingSettings BakeSettings()
    {
        string path = Folder + "WarehouseLighting.lighting";
        var settings = AssetDatabase.LoadAssetAtPath<LightingSettings>(path);
        if (settings == null)
        {
            settings = new LightingSettings();
            AssetDatabase.CreateAsset(settings, path);
        }
        settings.bakedGI = true;
        settings.realtimeGI = false;
        settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
        settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
        settings.directionalityMode = LightmapsMode.NonDirectional;
        settings.lightmapResolution = 8f;
        settings.lightmapMaxSize = 2048;
        settings.lightmapPadding = 4;
        settings.directSampleCount = 64;
        settings.indirectSampleCount = 384;
        settings.environmentSampleCount = 64;
        settings.maxBounces = 4;
        settings.ao = true;
        settings.aoMaxDistance = 1.2f;
        settings.aoExponentIndirect = 1.2f;
        EditorUtility.SetDirty(settings);
        return settings;
    }
}
