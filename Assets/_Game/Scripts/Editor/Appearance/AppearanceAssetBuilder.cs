using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>외형 텍스처와 헤어 메시를 에셋·프리팹·씬에 연결한다. 여러 번 실행해도 결과가 같다.</summary>
public static class AppearanceAssetBuilder
{
    private const string Character = "Assets/_Game/Characters/AfricanFootballPlayer/";
    private const string Source = Character + "Appearance/";
    private const string AssetsPath = "Assets/_Game/Resources/Pregame/AppearanceAssets.asset";
    private const string VisualPath = "Assets/_Game/Prefabs/PlayerVisual.prefab";
    private const string NetPlayerPath = "Assets/_Game/Prefabs/NetPlayer.prefab";

    // AppearanceOptions.HairStyles와 같은 순서. null은 메시 없이 두피만 칠하는 스타일이다.
    private static readonly string[] HairMeshes =
    {
        null, null, "Crew", "SidePart", "Quiff", "SlickBack", "Mohawk", "Afro", "CurlyTop", "Cornrows", "Locs", "Bun", "Long",
        "Crop", "SoftMohawk", "Fringe", "Curtains", "Wavy", "Mullet", "CurlyMid", "HighTop",
        "Twists", "BraidsBack", "Ponytail", "TopKnot"
    };

    [MenuItem("Tools/Futsal/Appearance/Build Assets")]
    public static void BuildAssets()
    {
        ConfigureTextures();
        MakeReadable(Character + "AfricanFootballPlayer.fbx");
        AppearanceAssets assets = BuildCatalog();
        BuildVisual(assets);
        ConnectNetPlayer(assets);
        AssetDatabase.SaveAssets();
    }

    /// <summary>오프라인 연습에서 조종하는 Player의 모델을 꾸밀 수 있는 모델로 바꾼다(열린 씬 대상).</summary>
    [MenuItem("Tools/Futsal/Appearance/Use Customizable Player In Open Scene")]
    public static void ReplaceScenePlayer()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name != "Player" || !root.TryGetComponent(out CharacterAnimator bridge))
                continue;

            Transform old = root.transform.Find("Model");
            if (old == null || old.GetComponent<CharacterAppearanceView>() != null)
                return;

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(VisualPath), root.transform);
            visual.name = "Model";
            visual.transform.SetLocalPositionAndRotation(old.localPosition, old.localRotation);
            visual.AddComponent<SavedAppearanceApplier>();
            Object.DestroyImmediate(old.gameObject);
            Set(bridge, "animator", visual.GetComponent<Animator>());
            EditorSceneManager.MarkSceneDirty(scene);
        }
    }

    [MenuItem("Tools/Futsal/Appearance/Export Mesh For Art Scripts")]
    public static void ExportMesh()
    {
        string path = EditorUtility.SaveFilePanel("Export mesh", "", "BASE", "bin");
        if (path.Length == 0)
            return;

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Character + "AfricanFootballPlayer.fbx");
        var renderer = FindRenderer(model.transform, "BASE");
        Mesh mesh = renderer.sharedMesh;
        Vector3[] vertices = mesh.vertices, normals = mesh.normals;
        Vector2[] uv = mesh.uv;
        using var writer = new BinaryWriter(File.Create(path));
        writer.Write(vertices.Length);
        writer.Write(mesh.subMeshCount);
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = renderer.transform.TransformPoint(vertices[i]);
            Vector3 n = renderer.transform.TransformDirection(normals[i]);
            foreach (float value in new[] { p.x, p.y, p.z, n.x, n.y, n.z, uv[i].x, uv[i].y })
                writer.Write(value);
        }
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            int[] triangles = mesh.GetTriangles(i);
            writer.Write(triangles.Length);
            foreach (int index in triangles)
                writer.Write(index);
        }
    }

    private static void ConfigureTextures()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Source + "Textures" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = !path.Contains("Mask");
            importer.alphaIsTransparency = path.EndsWith("Eyelashes.png");
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Source + "Hair" }))
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.useFileScale = false;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    /// <summary>얼굴을 빚으려면 실행 중에 정점을 읽을 수 있어야 한다.</summary>
    private static void MakeReadable(string modelPath)
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
        if (importer.isReadable)
            return;
        importer.isReadable = true;
        importer.SaveAndReimport();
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
        assets.skinFace = Texture("SkinFace");
        assets.skinTorso = Texture("SkinTorso");
        assets.skinArms = Texture("SkinArms");
        assets.skinLegs = Texture("SkinLegs");
        assets.faceHairMask = Texture("FaceHairMask");
        assets.faceBrowMask = Texture("FaceBrowMask");
        assets.torsoHairMask = Texture("TorsoHairMask");
        assets.faceDetailMask = Texture("FaceDetailMask");
        assets.iris = Texture("Iris");
        assets.shirtBlue = Texture("ShirtBlue");
        assets.shirtRed = Texture("ShirtRed");
        assets.hair = LoadMaterial("Hair", material =>
        {
            material.SetTexture("_BaseMap", Texture("HairStrands"));
            material.SetFloat("_Smoothness", .3f);
            material.SetFloat("_Cull", (float)CullMode.Off);
        });

        assets.hairMeshes = new Mesh[HairMeshes.Length];
        for (int i = 0; i < HairMeshes.Length; i++)
            if (HairMeshes[i] != null)
                assets.hairMeshes[i] = AssetDatabase.LoadAssetAtPath<Mesh>(Source + "Hair/Hair" + HairMeshes[i] + ".obj");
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

    private static void ConnectVisual(GameObject model, AppearanceAssets assets)
    {
        if (!model.TryGetComponent(out CharacterAppearanceView view))
            view = model.AddComponent<CharacterAppearanceView>();
        Set(view, "assets", assets);
        Set(view, "body", model.transform.Find("AfricanFootballPlayerVisual"));
        Set(view, "skin", FindRenderer(model.transform, "BASE"));
        Set(view, "lashes", FindRenderer(model.transform, "Eyelashes"));
        Set(view, "shirt", FindRenderer(model.transform, "SHIRT"));
        Set(view, "shoes", FindRenderer(model.transform, "SHOES"));

        // 원본 모델은 투명해야 할 각막이 불투명해 눈동자를 가리고, 속눈썹은 검은 판으로 보인다.
        Material moisture = LoadMaterial("EyeMoisture", material =>
        {
            SetTransparent(material);
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, .04f));
            material.SetFloat("_Smoothness", .95f);
            // 주변 반사가 눈동자를 회색으로 덮지 않게 하고 빛 반짝임만 남긴다.
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        });
        Material lashes = LoadMaterial("Eyelashes", material =>
        {
            SetTransparent(material);
            material.SetTexture("_BaseMap", Texture("Eyelashes"));
            material.SetColor("_BaseColor", new Color(.03f, .025f, .02f, 1f));
            material.SetFloat("_Smoothness", .1f);
            material.SetFloat("_Cull", (float)CullMode.Off);
        });
        foreach (string name in new[] { "BASE", "Eyelashes" })
        {
            SkinnedMeshRenderer renderer = FindRenderer(model.transform, name);
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i].name == "EyeMoisture") materials[i] = moisture;
                else if (materials[i].name == "Eyelashes") materials[i] = lashes;
            }
            renderer.sharedMaterials = materials;
        }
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
}
