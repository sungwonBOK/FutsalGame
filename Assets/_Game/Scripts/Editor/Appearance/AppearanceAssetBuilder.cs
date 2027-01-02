using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>외형 텍스처와 헤어 메시를 에셋·프리팹·씬에 연결한다. 여러 번 실행해도 결과가 같다.</summary>
public static class AppearanceAssetBuilder
{
    private const string Character = "Assets/_Game/Characters/Player/";
    private const string Source = Character + "Appearance/";
    private const string AssetsPath = "Assets/_Game/Resources/Pregame/AppearanceAssets.asset";
    private const string VisualPath = "Assets/_Game/Prefabs/PlayerVisual.prefab";
    private const string NetPlayerPath = "Assets/_Game/Prefabs/NetPlayer.prefab";

    [MenuItem("Tools/Futsal/Appearance/Build Assets")]
    public static void BuildAssets()
    {
        ConfigureTextures();
        PlayerModelBuilder.Import();
        PlayerModelBuilder.BuildMorphs();
        AppearanceAssets assets = BuildCatalog();
        BuildVisual(assets);
        ConnectNetPlayer(assets);
        AssetDatabase.SaveAssets();
    }

    /// <summary>오프라인 연습에서 조종하는 Player와 상대 Opponent의 모델을 꾸밀 수 있는 모델로 바꾼다(열린 씬 대상).</summary>
    [MenuItem("Tools/Futsal/Appearance/Use Customizable Players In Open Scene")]
    public static void ReplaceScenePlayers()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if ((root.name != "Player" && root.name != "Opponent") || !root.TryGetComponent(out CharacterAnimator bridge))
                continue;

            Transform old = root.transform.Find("Model");
            if (old == null || old.GetComponent<CharacterAppearanceView>() != null)
                continue;

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath), root.transform);
            visual.name = "Model";
            visual.transform.SetLocalPositionAndRotation(old.localPosition, old.localRotation);
            if (root.name == "Player")
                visual.AddComponent<SavedAppearanceApplier>();
            else
                visual.AddComponent<PracticeOpponentAppearance>();
            Object.DestroyImmediate(old.gameObject);
            Set(bridge, "animator", visual.GetComponent<Animator>());
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }

    private static void ConfigureTextures()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Source + "Textures" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool map = name.EndsWith("Map");
            bool folds = name.EndsWith("Folds"), pattern = name.StartsWith("Kit") && !folds;
            bool brow = name.StartsWith("Brow");
            importer.textureType = name == "SkinPores" || folds ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !map && !folds && !pattern && !brow && !name.Contains("Mask") && name != "FaceRelief" && name != "SkinPores" && !name.StartsWith("Hair");
            importer.wrapMode = brow ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            // 알파를 자료로 쓰는 텍스처의 색이 투명한 곳에서 번지지 않게 한다.
            importer.alphaIsTransparency = name == "Eyelashes";
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.mipmapEnabled = !map;
            importer.mipMapsPreserveCoverage = name.StartsWith("Hair");
            importer.alphaTestReferenceValue = .38f;
            importer.anisoLevel = 4;
            importer.isReadable = map;
            importer.textureCompression = map ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
    }

    private static AppearanceAssets BuildCatalog()
    {
        var assets = AssetDatabase.LoadAssetAtPath<AppearanceAssets>(AssetsPath);
        if (assets == null)
        {
            assets = ScriptableObject.CreateInstance<AppearanceAssets>();
            AssetDatabase.CreateAsset(assets, AssetsPath);
        }

        assets.headComposeShader = AssetDatabase.LoadAssetAtPath<Shader>(Source + "HeadCompose.shader");
        assets.morphs = AssetDatabase.LoadAssetAtPath<TextAsset>(PlayerModelBuilder.MorphsPath);
        assets.skinFace = Texture("SkinFace");
        assets.skinBody = Texture("SkinBody");
        assets.faceHairMask = Texture("FaceHairMask");
        assets.faceDetailMask = Texture("FaceDetailMask");
        assets.faceRelief = Texture("FaceRelief");
        assets.scalpMap = Texture("ScalpMap");
        assets.beardMap = Texture("BeardMap");
        assets.brows = new Texture2D[AppearanceOptions.BrowStyles.Length];
        for (int i = 0; i < assets.brows.Length; i++)
            assets.brows[i] = Texture("Brow" + i);
        assets.iris = Texture("Iris");
        assets.kitShirt = Texture("KitShirt");
        assets.kitShorts = Texture("KitShorts");
        assets.kitSocks = Texture("KitSocks");
        assets.boots = Texture("Boots");
        assets.hairStrands = Texture("HairStrands");
        assets.hairCurls = Texture("HairCurls");
        assets.hair = LoadMaterial("Hair", material =>
        {
            material.shader = Shader.Find("Futsal/Hair");
            material.SetTexture("_BaseMap", assets.hairStrands);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = -1;
        });
        BuildPortraitLook();
        assets.portraitBackdrop = LoadMaterial("PortraitBackdrop", material => material.shader = Shader.Find("Futsal/Portrait Backdrop"));
        assets.portraitFloor = LoadMaterial("PortraitFloor", material =>
        {
            SetTransparent(material);
            material.SetTexture("_BaseMap", Texture("PortraitFloor"));
            material.SetFloat("_Smoothness", 0f);
            material.SetFloat("_SpecularHighlights", 0f);
            material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            material.SetFloat("_BlendModePreserveSpecular", 0f);
            material.SetColor("_BaseColor", new Color(.55f, .55f, .55f, 1f));
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        });
        EditorUtility.SetDirty(assets);
        return assets;
    }

    private static void BuildVisual(AppearanceAssets assets)
    {
        GameObject netPlayer = PrefabUtility.LoadPrefabContents(NetPlayerPath);
        try
        {
            GameObject model = Object.Instantiate(netPlayer.transform.Find("Model").gameObject);
            model.name = "PlayerVisual";
            model.transform.localPosition = Vector3.zero;
            ConnectVisual(model, assets);
            assets.previewPrefab = PrefabUtility.SaveAsPrefabAsset(model, VisualPath);
            EditorUtility.SetDirty(assets);
            Object.DestroyImmediate(model);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(netPlayer);
        }
    }

    private static void ConnectNetPlayer(AppearanceAssets assets)
    {
        GameObject netPlayer = PrefabUtility.LoadPrefabContents(NetPlayerPath);
        try
        {
            ConnectVisual(netPlayer.transform.Find("Model").gameObject, assets);
            if (!netPlayer.TryGetComponent(out NetworkPlayerAppearance _))
                netPlayer.AddComponent<NetworkPlayerAppearance>();
            PrefabUtility.SaveAsPrefabAsset(netPlayer, NetPlayerPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(netPlayer);
        }
    }

    private const string BodyName = "PlayerBody";

    /// <summary>Model 아래의 예전 모델을 지우고 새 모델을 넣은 뒤, 외형을 입히는 데 필요한 것을 연결한다.</summary>
    private static void ConnectVisual(GameObject model, AppearanceAssets assets)
    {
        for (int i = model.transform.childCount - 1; i >= 0; i--)
            Object.DestroyImmediate(model.transform.GetChild(i).gameObject);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelBuilder.ModelPath);
        var body = (GameObject)PrefabUtility.InstantiatePrefab(source, model.transform);
        PrefabUtility.UnpackPrefabInstance(body, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        body.name = BodyName;
        body.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        // 동작은 Model의 Animator가 재생한다.
        if (body.TryGetComponent(out Animator own))
            Object.DestroyImmediate(own);
        model.GetComponent<Animator>().avatar = source.GetComponent<Animator>().avatar;
        foreach (Transform each in body.GetComponentsInChildren<Transform>(true))
            each.gameObject.layer = model.layer;
        PlayerModelBuilder.AddHeadFrame(body.transform);

        if (!model.TryGetComponent(out CharacterAppearanceView view))
            view = model.AddComponent<CharacterAppearanceView>();
        Set(view, "assets", assets);
        Set(view, "body", body.transform);
        Set(view, "skin", FindRenderer(model.transform, "Body"));
        Set(view, "eyes", FindRenderer(model.transform, "Eyes"));
        Set(view, "lashes", FindRenderer(model.transform, "Lashes"));
        Set(view, "brows", FindRenderer(model.transform, "Brows"));
        Set(view, "shirt", FindRenderer(model.transform, "Shirt"));
        Set(view, "shorts", FindRenderer(model.transform, "Shorts"));
        Set(view, "socks", FindRenderer(model.transform, "Socks"));
        Set(view, "shoes", FindRenderer(model.transform, "Shoes"));

        Material lashes = LoadMaterial("Eyelashes", material =>
        {
            // 빛을 받는 재질은 투명한 곳에도 윤기가 얹혀 눈꺼풀에 막이 생긴다.
            material.shader = Shader.Find("Universal Render Pipeline/Unlit");
            material.shaderKeywords = System.Array.Empty<string>();
            SetTransparent(material);
            material.SetTexture("_BaseMap", Texture("Eyelashes"));
            material.SetColor("_BaseColor", new Color(.05f, .04f, .035f, .92f));
            material.SetFloat("_Cull", (float)CullMode.Off);
        });
        Material Skin(string name, float pores, float tiling) => LoadMaterial(name, material =>
        {
            material.shader = Shader.Find("Futsal/Skin");
            material.SetTexture("_DetailNormalMap", Texture("SkinPores"));
            // 얼굴은 모공을 직접 그려 두었으므로 반복 무늬를 아주 약하게만 더한다.
            material.SetFloat("_PoreDepth", pores);
            material.SetFloat("_PoreTiling", tiling);
            material.SetFloat("_CoveredBelow", 0f);
        });
        Wear(model, "Body", name => name == "Face" ? Skin("Face", .10f, 30f) : Skin("Skin", .40f, 60f));
        Wear(model, "Eyes", _ => LoadMaterial("Eyes", material => material.shader = Shader.Find("Futsal/Eye")));
        Wear(model, "Lashes", _ => lashes);
        Wear(model, "Brows", _ => LoadMaterial("Brows", material =>
        {
            material.shader = Shader.Find("Futsal/Brow");
            material.SetShaderPassEnabled("ShadowCaster", false);
        }));
        Wear(model, "Shirt", name => ClothMaterial("KitShirt", name, 330f, .30f, .5f));
        Wear(model, "Shorts", name => ClothMaterial("KitShorts", name, 0f, .34f, .45f));
        Wear(model, "Socks", name => ClothMaterial("KitSocks", name, 0f, .16f, .6f));
        Wear(model, "Shoes", _ => ClothMaterial("Boots", "", 0f, .5f, .1f));
        foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            // 모양과 자세가 바뀌어도 화면 밖으로 잘못 걸러지지 않게 넉넉한 범위를 쓴다.
            renderer.updateWhenOffscreen = false;
            renderer.localBounds = new Bounds(renderer.localBounds.center, renderer.localBounds.size * 1.3f);
            if (renderer.name == "Brows" || renderer.name == "Lashes")
                renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
    }

    /// <summary>끝단 조각(이름이 Trim으로 끝남)은 무늬 없는 같은 천이다.</summary>
    private static Material ClothMaterial(string name, string part, float knit, float smoothness, float sheen)
    {
        bool trim = part.EndsWith("Trim");
        return LoadMaterial(name + (trim ? "Trim" : ""), material =>
        {
            material.shader = Shader.Find("Futsal/Cloth");
            material.SetTexture("_BaseMap", trim ? null : Texture(name));
            material.SetTexture("_BumpMap", null);
            // 소매와 밑단 안쪽이 보이므로 천은 양면을 그린다.
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_Knit", trim ? 0f : knit);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Sheen", sheen);
        });
    }

    /// <summary>메시의 조각마다, 모델에 적힌 조각 이름으로 재질을 골라 입힌다.</summary>
    private static void Wear(GameObject model, string part, System.Func<string, Material> pick)
    {
        SkinnedMeshRenderer renderer = FindRenderer(model.transform, part);
        renderer.sharedMaterials = System.Array.ConvertAll(renderer.sharedMaterials, material => pick(material != null ? material.name : ""));
    }

    private static void SetTransparent(Material material)
    {
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.SetOverrideTag("RenderType", "Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetShaderPassEnabled("ShadowCaster", false);
        material.renderQueue = (int)RenderQueue.Transparent;
    }

    private static Material LoadMaterial(string name, System.Action<Material> configure)
    {
        string path = Source + "Materials/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, path);
        }
        configure(material);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Texture2D Texture(string name) =>
        AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "Textures/" + name + ".png");

    private static SkinnedMeshRenderer FindRenderer(Transform root, string name)
    {
        foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (renderer.name == name)
                return renderer;
        throw new KeyNotFoundException(name);
    }

    private static void Set(Object target, string field, Object value)
    {
        var serialized = new SerializedObject(target);
        serialized.FindProperty(field).objectReferenceValue = value;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>미리보기 촬영장의 색 보정. 경기 화면의 보정이 섞이지 않도록 쓰지 않는 효과도 꺼 둔다.</summary>
    private static void BuildPortraitLook()
    {
        const string path = "Assets/_Game/Resources/" + PortraitSet.LookPath + ".asset";
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null)
            return;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        Effect<Tonemapping>().mode.Override(TonemappingMode.Neutral);
        var color = Effect<ColorAdjustments>();
        color.postExposure.Override(.05f);
        color.contrast.Override(9f);
        color.saturation.Override(12f);
        color.colorFilter.Override(Color.white);
        var bloom = Effect<Bloom>();
        bloom.threshold.Override(1.05f);
        bloom.intensity.Override(.22f);
        bloom.scatter.Override(.6f);
        Effect<Vignette>().intensity.Override(0f);
        Effect<DepthOfField>().mode.Override(DepthOfFieldMode.Off);
        Effect<MotionBlur>().intensity.Override(0f);
        Effect<ChromaticAberration>().intensity.Override(0f);
        Effect<FilmGrain>().intensity.Override(0f);
        AssetDatabase.SaveAssetIfDirty(profile);

        T Effect<T>() where T : VolumeComponent
        {
            T effect = profile.Add<T>();
            effect.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
        }
    }
}
