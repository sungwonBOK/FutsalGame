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
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool map = name.EndsWith("Map");
            importer.textureType = name == "SkinPores" ? TextureImporterType.NormalMap : TextureImporterType.Default;
            importer.sRGBTexture = !map && !name.Contains("Mask") && name != "FaceRelief" && name != "SkinPores" && !name.StartsWith("Hair");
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
        assets.faceBrowMaskMore = Texture("FaceBrowMaskMore");
        assets.faceDetailMask = Texture("FaceDetailMask");
        assets.faceRelief = Texture("FaceRelief");
        assets.scalpMap = Texture("ScalpMap");
        assets.torsoScalpMap = Texture("TorsoScalpMap");
        assets.beardMap = Texture("BeardMap");
        assets.iris = Texture("Iris");
        assets.shirtBlue = Texture("ShirtBlue");
        assets.shirtRed = Texture("ShirtRed");
        assets.hairStrands = Texture("HairStrands");
        assets.hairCurls = Texture("HairCurls");
        assets.hair = LoadMaterial("Hair", material =>
        {
            material.shader = Shader.Find("Futsal/Hair");
            material.SetTexture("_BaseMap", assets.hairStrands);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = -1;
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
            // 검은 막에 빛을 더하기만 해서, 눈동자를 뿌옇게 덮지 않고 물기의 반짝임만 남긴다.
            material.SetFloat("_Blend", 2f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.One);
            material.SetColor("_BaseColor", new Color(0f, 0f, 0f, 1f));
            material.SetFloat("_Smoothness", .95f);
            material.SetFloat("_EnvironmentReflections", 0f);
            material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        });
        Material lashes = LoadMaterial("Eyelashes", material =>
        {
            // 빛을 받는 재질은 투명한 곳에도 윤기가 얹혀 눈꺼풀에 막이 생긴다.
            material.shader = Shader.Find("Universal Render Pipeline/Unlit");
            material.shaderKeywords = System.Array.Empty<string>();
            SetTransparent(material);
            material.SetTexture("_BaseMap", Texture("Eyelashes"));
            material.SetColor("_BaseColor", new Color(.03f, .025f, .02f, 1f));
            material.SetFloat("_Cull", (float)CullMode.Off);
        });
        var parts = new Dictionary<string, Material> { ["EyeMoisture"] = moisture, ["Eyelashes"] = lashes };
        foreach (string part in new[] { "Face", "Torso", "Arms", "Legs" })
            parts[part] = LoadMaterial(part, material =>
            {
                material.shader = Shader.Find("Futsal/Skin");
                material.SetTexture("_DetailNormalMap", Texture("SkinPores"));
                // 얼굴은 모공을 직접 그려 두었으므로 반복 무늬를 아주 약하게만 더한다.
                material.SetFloat("_PoreDepth", part == "Face" ? .10f : .45f);
                material.SetFloat("_PoreTiling", part == "Face" ? 30f : 22f);
            });
        foreach (string part in new[] { "Pupils", "Sclera" })
            parts[part] = LoadMaterial(part, material => material.shader = Shader.Find("Futsal/Eye"));
        SkinnedMeshRenderer shirt = FindRenderer(model.transform, "SHIRT");
        shirt.sharedMesh = LoadShirt(shirt);
        SkinnedMeshRenderer shorts = FindRenderer(model.transform, "SHORTS");
        shorts.sharedMaterials = System.Array.ConvertAll(shorts.sharedMaterials, original => LoadMaterial(original.name, material =>
        {
            if (material != original)
                material.CopyPropertiesFromMaterial(original);
            material.SetFloat("_Smoothness", .12f); // 가죽처럼 번들거리지 않는 천
            material.SetFloat("_Metallic", 0f);
        }));
        foreach (string name in new[] { "BASE", "Eyelashes" })
        {
            SkinnedMeshRenderer renderer = FindRenderer(model.transform, name);
            Material[] materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                // 재질 이름은 부위 이름이며 Face.1처럼 번호가 붙기도 한다.
                if (parts.TryGetValue(materials[i].name.Split('.')[0], out Material replacement))
                    materials[i] = replacement;
            // 속눈썹 메시의 두 번째 조각은 눈꺼풀을 덮는 뿌연 막이라 재질을 주지 않아 그리지 않는다.
            if (name == "Eyelashes")
                System.Array.Resize(ref materials, 1);
            renderer.sharedMaterials = materials;
        }
    }

    /// <summary>근육에 달라붙은 원본 셔츠를 헐렁하게 늘어뜨린 메시로 바꿔 둔다.</summary>
    private static Mesh LoadShirt(SkinnedMeshRenderer shirt)
    {
        const string path = Source + "Shirt.asset";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Character + "AfricanFootballPlayer.fbx");
        Mesh draped = ShirtDrape.Drape(FindRenderer(model.transform, "SHIRT"));
        var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved == null)
        {
            AssetDatabase.CreateAsset(draped, path);
            return draped;
        }
        EditorUtility.CopySerialized(draped, saved);
        Object.DestroyImmediate(draped);
        return saved;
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
