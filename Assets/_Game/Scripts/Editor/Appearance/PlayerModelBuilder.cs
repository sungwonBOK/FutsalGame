using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 블렌더에서 만든 캐릭터 모델(Player.fbx)을 게임이 쓰는 형태로 준비한다: 사람 골격 설정, 머리 기준 좌표,
/// 조절값마다 모양이 바뀌는 자료. 모델이나 조절 항목을 다시 만들면 Build Assets로 다시 실행한다.
/// </summary>
public static class PlayerModelBuilder
{
    public const string ModelPath = "Assets/_Game/Characters/Player/Player.fbx";
    public const string MorphsPath = "Assets/_Game/Characters/Player/PlayerMorphs.bytes";
    private const string Source = "ArtSource/CharacterAppearance/Player/";
    private const string SourceMagic = "FBM1";

    [Serializable]
    private sealed class HeadFrameData
    {
        public float scale;
        public float[] origin;
    }

    private static readonly HumanBodyBones[] ArmL = { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.LeftMiddleProximal };
    private static readonly HumanBodyBones[] ArmR = { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.RightMiddleProximal };
    private static readonly HumanBodyBones[] LegL = { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot };
    private static readonly HumanBodyBones[] LegR = { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot };

    /// <summary>모델을 사람 골격으로 읽고, 실행 중에 정점을 읽고 쓸 수 있게 한다.</summary>
    public static void Import()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.isReadable = true;
        importer.importBlendShapes = false;
        importer.importAnimation = false;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.CalculateMikk;
        importer.maxBonesPerVertex = 4;
        importer.meshCompression = ModelImporterMeshCompression.Off;
        importer.generateSecondaryUV = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.SaveAndReimport();
        UseTPose(importer);
    }

    /// <summary>
    /// 모델은 팔을 내린 자세로 묶여 있다. 그 자세를 그대로 두고, 동작을 옮겨 받는 기준 자세만 팔을 벌린 자세로 알려 준다.
    /// </summary>
    private static void UseTPose(ModelImporter importer)
    {
        GameObject model = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath));
        try
        {
            var animator = model.GetComponent<Animator>();
            foreach (HumanBodyBones[] arm in new[] { ArmL, ArmR })
                for (int k = 0; k < 3; k++)
                {
                    Transform bone = animator.GetBoneTransform(arm[k]), child = animator.GetBoneTransform(arm[k + 1]);
                    if (child != null)
                        Aim(bone, child, new Vector3(bone.position.x > model.transform.position.x ? 1f : -1f, 0f, 0f));
                }
            foreach (HumanBodyBones[] leg in new[] { LegL, LegR })
                for (int k = 0; k < 2; k++)
                {
                    Transform bone = animator.GetBoneTransform(leg[k]), child = animator.GetBoneTransform(leg[k + 1]);
                    Vector3 along = (child.position - bone.position).normalized;
                    Aim(bone, child, new Vector3(0f, along.y, along.z));
                }

            var all = new Dictionary<string, Transform>();
            foreach (Transform each in model.GetComponentsInChildren<Transform>())
                all[each.name] = each;
            HumanDescription human = importer.humanDescription;
            SkeletonBone[] skeleton = human.skeleton;
            for (int k = 0; k < skeleton.Length; k++)
                if (all.TryGetValue(skeleton[k].name, out Transform posed) && posed != model.transform)
                    skeleton[k].rotation = posed.localRotation;
            human.skeleton = skeleton;
            importer.humanDescription = human;
            importer.SaveAndReimport();
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(model);
        }
    }

    private static void Aim(Transform bone, Transform child, Vector3 direction) =>
        bone.rotation = Quaternion.FromToRotation((child.position - bone.position).normalized, direction.normalized) * bone.rotation;

    /// <summary>머리 뼈 아래에 머리 기준 좌표를 만든다. 예전 모델의 머리와 같은 자리·크기가 되도록 잰 값을 쓴다.</summary>
    /// <param name="root">모델의 맨 위 트랜스폼(기본 자세).</param>
    public static Transform AddHeadFrame(Transform root)
    {
        var data = JsonUtility.FromJson<HeadFrameData>(File.ReadAllText(Source + "HeadFrame.json"));
        Transform head = null;
        foreach (Transform each in root.GetComponentsInChildren<Transform>(true))
            if (each.name == AppearanceBoneRig.HeadBone)
                head = each;
        if (head == null)
            throw new InvalidOperationException("모델에 머리 뼈가 없습니다.");

        Transform frame = head.Find(AppearanceBoneRig.HeadFrame);
        if (frame == null)
        {
            frame = new GameObject(AppearanceBoneRig.HeadFrame).transform;
            frame.SetParent(head, false);
        }
        frame.SetPositionAndRotation(root.TransformPoint(new Vector3(data.origin[0], data.origin[1], data.origin[2])), root.rotation);
        Vector3 parent = head.lossyScale;
        float size = root.lossyScale.y / data.scale;
        frame.localScale = new Vector3(size / parent.x, size / parent.y, size / parent.z);
        return frame;
    }

    /// <summary>블렌더가 적은 변형 자료를 유니티가 읽어 들인 메시의 정점 순서에 맞춰 다시 적는다.</summary>
    public static void BuildMorphs()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var meshes = new Dictionary<string, Mesh>();
        foreach (SkinnedMeshRenderer renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            meshes[renderer.name] = renderer.sharedMesh;

        using var reader = new BinaryReader(File.OpenRead(Source + "Player.morphs"));
        if (Encoding.ASCII.GetString(reader.ReadBytes(4)) != SourceMagic)
            throw new InvalidDataException("Player.morphs의 형식이 다릅니다.");
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes(AppearanceMorphs.Magic));

        int meshCount = reader.ReadInt32();
        long countAt = stream.Position;
        writer.Write(0);
        int written = 0;
        for (int m = 0; m < meshCount; m++)
        {
            string name = ReadName(reader);
            int count = reader.ReadInt32();
            float[] positions = ReadFloats(reader, count * 3);
            int[] start = ReadInts(reader, count + 1);
            int[] point = ReadInts(reader, start[count]);
            float[] share = ReadFloats(reader, start[count]);
            if (!meshes.TryGetValue(name, out Mesh mesh))
            {
                Debug.LogWarning("[PlayerModelBuilder] 모델에 없는 메시: " + name);
                continue;
            }
            WriteFollower(writer, name, mesh, count, positions, start, point, share);
            written++;
        }

        int points = reader.ReadInt32(), morphs = reader.ReadInt32();
        writer.Write(points);
        writer.Write(morphs);
        for (int m = 0; m < morphs; m++)
        {
            writer.Write(ReadName(reader));
            int count = reader.ReadInt32();
            writer.Write(count);
            writer.Write(reader.ReadBytes(count * 4));
            writer.Write(reader.ReadBytes(count * 12));
        }
        writer.Flush();
        stream.Position = countAt;
        writer.Write(written);
        writer.Flush();
        File.WriteAllBytes(MorphsPath, stream.ToArray());
        AssetDatabase.ImportAsset(MorphsPath);

        var check = new AppearanceMorphs(File.ReadAllBytes(MorphsPath));
        if (check.UnknownNames.Count > 0)
            throw new InvalidDataException("게임이 모르는 조절 이름: " + string.Join(", ", check.UnknownNames));
    }

    private static void WriteFollower(BinaryWriter writer, string name, Mesh mesh, int sourceCount, float[] positions, int[] start, int[] point, float[] share)
    {
        Vector3[] vertices = mesh.vertices;
        Vector2[] ids = mesh.uv2;
        if (ids.Length != vertices.Length)
            throw new InvalidDataException(name + " 메시에 정점 번호(UV2)가 없습니다.");
        var source = new int[vertices.Length];
        for (int i = 0; i < source.Length; i++)
        {
            source[i] = Mathf.RoundToInt(ids[i].x * 1024f - .5f) + 1024 * Mathf.RoundToInt(ids[i].y * 1024f - .5f);
            if (source[i] < 0 || source[i] >= sourceCount)
                throw new InvalidDataException(name + " 메시의 정점 번호가 범위를 벗어났습니다: " + source[i]);
        }

        // 블렌더 좌표를 이 메시의 좌표로 옮기는 회전·배율을 같은 점들의 위치에서 구한다.
        Vector3 meanU = Vector3.zero, meanB = Vector3.zero;
        var blender = new Vector3[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            blender[i] = new Vector3(positions[source[i] * 3], positions[source[i] * 3 + 1], positions[source[i] * 3 + 2]);
            meanU += vertices[i];
            meanB += blender[i];
        }
        meanU /= source.Length;
        meanB /= source.Length;
        var cross = new double[3, 3];
        var spread = new double[3, 3];
        for (int i = 0; i < source.Length; i++)
        {
            Vector3 u = vertices[i] - meanU, b = blender[i] - meanB;
            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    cross[r, c] += u[r] * b[c];
                    spread[r, c] += b[r] * b[c];
                }
        }
        double[,] turn = Multiply(cross, Invert(spread));
        float worst = 0f;
        for (int i = 0; i < source.Length; i++)
        {
            Vector3 b = blender[i] - meanB, guess = meanU;
            for (int r = 0; r < 3; r++)
                guess[r] += (float)(turn[r, 0] * b.x + turn[r, 1] * b.y + turn[r, 2] * b.z);
            worst = Mathf.Max(worst, (guess - vertices[i]).magnitude);
        }
        float size = mesh.bounds.size.magnitude;
        if (worst > size * 1e-3f)
            throw new InvalidDataException($"{name} 메시가 변형 자료와 맞지 않습니다(최대 차이 {worst}, 크기 {size}). 모델과 자료를 함께 다시 만드세요.");

        writer.Write(name);
        writer.Write(source.Length);
        for (int c = 0; c < 3; c++)
            for (int r = 0; r < 3; r++)
                writer.Write((float)turn[r, c]);
        foreach (int id in source)
            writer.Write(id);
        int total = 0;
        writer.Write(total);
        foreach (int id in source)
        {
            total += start[id + 1] - start[id];
            writer.Write(total);
        }
        foreach (int id in source)
            for (int k = start[id]; k < start[id + 1]; k++)
                writer.Write(point[k]);
        foreach (int id in source)
            for (int k = start[id]; k < start[id + 1]; k++)
                writer.Write(share[k]);
    }

    private static double[,] Multiply(double[,] a, double[,] b)
    {
        var result = new double[3, 3];
        for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                for (int k = 0; k < 3; k++)
                    result[r, c] += a[r, k] * b[k, c];
        return result;
    }

    private static double[,] Invert(double[,] m)
    {
        double a = m[1, 1] * m[2, 2] - m[1, 2] * m[2, 1], b = m[1, 2] * m[2, 0] - m[1, 0] * m[2, 2], c = m[1, 0] * m[2, 1] - m[1, 1] * m[2, 0];
        double determinant = m[0, 0] * a + m[0, 1] * b + m[0, 2] * c;
        return new[,]
        {
            { a / determinant, (m[0, 2] * m[2, 1] - m[0, 1] * m[2, 2]) / determinant, (m[0, 1] * m[1, 2] - m[0, 2] * m[1, 1]) / determinant },
            { b / determinant, (m[0, 0] * m[2, 2] - m[0, 2] * m[2, 0]) / determinant, (m[0, 2] * m[1, 0] - m[0, 0] * m[1, 2]) / determinant },
            { c / determinant, (m[0, 1] * m[2, 0] - m[0, 0] * m[2, 1]) / determinant, (m[0, 0] * m[1, 1] - m[0, 1] * m[1, 0]) / determinant }
        };
    }

    private static string ReadName(BinaryReader reader) => Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));

    private static int[] ReadInts(BinaryReader reader, int count)
    {
        var values = new int[count];
        Buffer.BlockCopy(reader.ReadBytes(count * 4), 0, values, 0, count * 4);
        return values;
    }

    private static float[] ReadFloats(BinaryReader reader, int count)
    {
        var values = new float[count];
        Buffer.BlockCopy(reader.ReadBytes(count * 4), 0, values, 0, count * 4);
        return values;
    }
}
