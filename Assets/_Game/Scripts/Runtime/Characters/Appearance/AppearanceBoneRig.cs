using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 캐릭터 모델의 뼈 이름을 아는 유일한 곳. 키와 머리 크기처럼 뼈로 바꾸는 값을 입히고, 머리 기준 좌표를 알려 준다.
/// 얼굴과 몸의 모양은 뼈가 아니라 AppearanceMorphs가 바꾼다.
/// </summary>
public sealed class AppearanceBoneRig
{
    public const string HeadBone = "head";
    /// <summary>머리 뼈 아래에 둔 기준 좌표. 머리카락·얼굴 빚기·사진 맞춤의 숫자가 모두 이 좌표로 적혀 있다.</summary>
    public const string HeadFrame = "HeadFrame";

    private const float HeightRange = .05f, HeadSizeRange = .06f;
    /// <summary>이 골격은 달리기·대기 동작에서 어깨가 처진다. 쇄골을 이만큼 들어 올린다(도).</summary>
    private const float ShoulderLift = 6f, ArmSettle = 1.5f;
    /// <summary>대기 동작은 고개를 숙이고 있다. 미리보기에서 목과 머리를 이만큼 든다(도).</summary>
    private const float HeadBack = 15f, NeckBack = 4f;
    private static readonly string[] Shoulders = { "clavicle_l", "clavicle_r" };
    private static readonly string[] UpperArms = { "upperarm_l", "upperarm_r" };

    private readonly Transform body, headBone, neck;
    private readonly Vector3 bodyRestScale, headRestScale;
    private readonly List<(Transform shoulder, Transform arm)> shoulders = new List<(Transform, Transform)>();

    /// <summary>머리 기준 좌표를 가진 트랜스폼.</summary>
    public Transform Head { get; }
    /// <summary>모델에 없어서 적용할 수 없는 뼈 이름. 모델 교체 때 빠진 항목을 찾는 데 쓴다.</summary>
    public IReadOnlyList<string> MissingBones { get; }

    /// <param name="body">Animator 아래에서 캐릭터 모델 전체를 감싸는 트랜스폼.</param>
    public AppearanceBoneRig(Transform body)
    {
        this.body = body;
        bodyRestScale = body.localScale;
        var transforms = new Dictionary<string, Transform>();
        foreach (Transform child in body.GetComponentsInChildren<Transform>(true))
            transforms.TryAdd(child.name, child);

        var missing = new List<string>();
        Transform Find(string name)
        {
            if (!transforms.TryGetValue(name, out Transform found))
                missing.Add(name);
            return found;
        }

        headBone = Find(HeadBone);
        neck = Find("neck_01");
        Head = Find(HeadFrame);
        if (headBone != null)
            headRestScale = headBone.localScale;
        for (int i = 0; i < Shoulders.Length; i++)
        {
            Transform shoulder = Find(Shoulders[i]), arm = Find(UpperArms[i]);
            if (shoulder != null && arm != null)
                shoulders.Add((shoulder, arm));
        }
        MissingBones = missing;
    }

    /// <summary>메시 좌표를 머리 기준 좌표로 옮기는 행렬(기본 자세 기준).</summary>
    public Matrix4x4 ToHead(SkinnedMeshRenderer renderer)
    {
        int index = System.Array.FindIndex(renderer.bones, bone => bone == headBone);
        Matrix4x4 frame = Matrix4x4.TRS(Head.localPosition, Head.localRotation, Head.localScale);
        return frame.inverse * renderer.sharedMesh.bindposes[index];
    }

    public void Apply(CharacterAppearance appearance)
    {
        float height = 1f + HeightRange * appearance.GetSlider(AppearanceSlider.BodyHeight);
        if (appearance.GetChoice(AppearanceChoice.Sex) == 1)
            height *= FemaleHeight;
        body.localScale = bodyRestScale * height;
        if (headBone != null)
            headBone.localScale = headRestScale * (1f + HeadSizeRange * appearance.GetSlider(AppearanceSlider.HeadSize));
    }

    /// <summary>여성 체형은 같은 골격을 쓰므로 키만 줄인다.</summary>
    private const float FemaleHeight = .94f;

    /// <summary>미리보기에서 고개를 들고 서게 한다. Animator가 포즈를 쓴 뒤(LateUpdate)에 부른다.</summary>
    public void StandUpright()
    {
        if (neck != null)
            neck.rotation = Quaternion.AngleAxis(-NeckBack, body.right) * neck.rotation;
        headBone.rotation = Quaternion.AngleAxis(-HeadBack, body.right) * headBone.rotation;
    }

    /// <summary>Animator가 포즈를 쓴 뒤(LateUpdate)에 부른다. 팔은 그대로 두고 어깨만 올린다.</summary>
    public void SettleShoulders()
    {
        foreach ((Transform shoulder, Transform arm) in shoulders)
        {
            Quaternion kept = arm.rotation;
            float side = Vector3.Dot(arm.position - shoulder.position, body.right) > 0f ? 1f : -1f;
            shoulder.rotation = Quaternion.AngleAxis(ShoulderLift * side, body.forward) * shoulder.rotation;
            arm.rotation = Quaternion.AngleAxis(ArmSettle * side, body.forward) * kept;
        }
    }
}
