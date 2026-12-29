using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 슬라이더 값을 현재 캐릭터 모델의 뼈 변형으로 바꾼다. 뼈 이름을 아는 유일한 곳이라, 모델을 교체하면 이 표만 다시 만든다.
/// 표의 값은 슬라이더가 최대(1)일 때의 이동(m)·배율 증가·회전(도)이다.
/// 이름의 '*'는 좌우 한 쌍이며, 이동 x는 바깥쪽, 회전 y·z는 바깥쪽이 벌어지고 올라가는 방향이 양수다.
/// </summary>
public sealed class AppearanceBoneRig
{
    public const string HeadBone = "head";

    private readonly struct Edit
    {
        public readonly AppearanceSlider Slider;
        public readonly string[] Bones;
        public readonly Vector3 Move, Scale, Turn;

        public Edit(AppearanceSlider slider, string bones, Vector3 move = default, Vector3 scale = default,
            Vector3 turn = default)
        {
            Slider = slider;
            Bones = bones.Split(' ');
            Move = move;
            Scale = scale;
            Turn = turn;
        }
    }

    private const string UpperLids = "*EyelidUpper *EyelidUpperInner *EyelidUpperOuter";
    private const string LowerLids = "*EyelidLower *EyelidLowerInner *EyelidLowerOuter";
    private const string Lids = UpperLids + " " + LowerLids + " *EyelidInner *EyelidOuter";
    private const string Brows = "CenterBrow *BrowInner *BrowMid *BrowOuter";
    private const string UpperLips = "LipUpperMiddle *LipUpperInner *LipUpperOuter";
    private const string LowerLips = "LipLowerMiddle *LipLowerInner *LipLowerOuter";
    private const string Lips = UpperLips + " " + LowerLips + " *LipCorner";

    private static readonly Edit[] Edits =
    {
        new Edit(AppearanceSlider.HeadWidth, HeadBone, scale: V(.07f, 0, 0)),
        new Edit(AppearanceSlider.HeadLength, HeadBone, scale: V(0, .06f, 0)),
        new Edit(AppearanceSlider.Cheekbones, "*CheekUpper", V(.006f, 0, .002f)),
        new Edit(AppearanceSlider.Cheekbones, "*SquintOuter", V(.002f, 0, 0)),
        new Edit(AppearanceSlider.CheekFullness, "*CheekLower", V(.007f, 0, .004f)),
        new Edit(AppearanceSlider.CheekFullness, "*NasolabialLower", V(.002f, 0, .001f)),
        new Edit(AppearanceSlider.JawWidth, "*JawClench", V(.011f, 0, 0)),
        new Edit(AppearanceSlider.JawWidth, "*CheekLower", V(.005f, 0, 0)),
        new Edit(AppearanceSlider.JawHeight, "*JawClench", V(0, -.008f, 0)),
        new Edit(AppearanceSlider.ChinLength, "Chin", V(0, -.009f, 0)),
        new Edit(AppearanceSlider.ChinLength, "BelowJaw", V(0, -.008f, 0)),
        new Edit(AppearanceSlider.ChinWidth, "Chin", scale: V(.35f, 0, 0)),
        new Edit(AppearanceSlider.ChinWidth, "BelowJaw", scale: V(.25f, 0, 0)),
        new Edit(AppearanceSlider.ChinForward, "Chin", V(0, 0, .008f)),
        new Edit(AppearanceSlider.ChinForward, "BelowJaw", V(0, 0, .005f)),

        new Edit(AppearanceSlider.BrowHeight, Brows, V(0, .005f, 0)),
        new Edit(AppearanceSlider.BrowTilt, "*BrowInner CenterBrow", V(0, -.003f, 0)),
        new Edit(AppearanceSlider.BrowTilt, "*BrowOuter", V(0, .004f, 0)),
        new Edit(AppearanceSlider.BrowDepth, Brows, V(0, 0, .004f)),

        new Edit(AppearanceSlider.EyeSize, Lids + " *Eye", scale: V(.13f, .13f, .05f)),
        new Edit(AppearanceSlider.EyeSpacing, Lids + " *Eye *SquintInner *SquintOuter", V(.0035f, 0, 0)),
        new Edit(AppearanceSlider.EyeSpacing, "*BrowInner *BrowMid *BrowOuter", V(.002f, 0, 0)),
        new Edit(AppearanceSlider.EyeHeight, Lids + " *Eye *SquintInner *SquintOuter", V(0, .004f, 0)),
        new Edit(AppearanceSlider.EyeTilt, Lids, turn: V(0, 0, 7f)),
        new Edit(AppearanceSlider.EyeOpen, UpperLids, turn: V(-7f, 0, 0)),
        new Edit(AppearanceSlider.EyeOpen, LowerLids, turn: V(4f, 0, 0)),

        new Edit(AppearanceSlider.NoseWidth, "*Nostril", V(.0035f, 0, 0)),
        new Edit(AppearanceSlider.NoseWidth, "*NasolabialUpper", V(.0015f, 0, 0)),
        new Edit(AppearanceSlider.NoseWidth, "Nose", scale: V(.2f, 0, 0)),
        new Edit(AppearanceSlider.NoseLength, "Nose *Nostril", V(0, -.005f, 0)),
        new Edit(AppearanceSlider.NoseProjection, "Nose", V(0, 0, .007f)),
        new Edit(AppearanceSlider.NoseProjection, "*Nostril", V(0, 0, .003f)),
        new Edit(AppearanceSlider.BridgeHeight, "MidNoseBridge", V(0, 0, .006f)),
        new Edit(AppearanceSlider.BridgeWidth, "MidNoseBridge", scale: V(.4f, 0, 0)),
        new Edit(AppearanceSlider.NoseTip, "Nose", V(0, .003f, 0), turn: V(-12f, 0, 0)),
        new Edit(AppearanceSlider.NostrilSize, "*Nostril", scale: V(.25f, .25f, .15f)),

        new Edit(AppearanceSlider.MouthWidth, "*LipCorner", V(.005f, 0, 0)),
        new Edit(AppearanceSlider.MouthWidth, "*LipUpperOuter *LipLowerOuter *NasolabialMouthCorner", V(.0035f, 0, 0)),
        new Edit(AppearanceSlider.MouthWidth, "*LipUpperInner *LipLowerInner", V(.0018f, 0, 0)),
        new Edit(AppearanceSlider.MouthHeight, Lips + " *NasolabialMouthCorner", V(0, .004f, 0)),
        new Edit(AppearanceSlider.UpperLip, UpperLips, V(0, .0015f, .0015f), V(0, .3f, 0)),
        new Edit(AppearanceSlider.LowerLip, LowerLips, V(0, -.0015f, .0015f), V(0, .3f, 0)),
        new Edit(AppearanceSlider.MouthCorners, "*LipCorner", V(0, .004f, 0)),
        new Edit(AppearanceSlider.LipForward, Lips, V(0, 0, .004f)),

        new Edit(AppearanceSlider.EarSize, "*Ear", scale: V(.2f, .2f, .2f)),
        new Edit(AppearanceSlider.EarAngle, "*Ear", turn: V(0, 16f, 0)),

        new Edit(AppearanceSlider.ShoulderWidth, "*ShldrBend", V(.022f, 0, 0)),
        new Edit(AppearanceSlider.NeckThickness, "neckLower", scale: V(.12f, 0, .12f)),
        new Edit(AppearanceSlider.NeckThickness, HeadBone, scale: V(-.107f, 0, -.107f)),
        new Edit(AppearanceSlider.ChestSize, "*Pectoral", scale: V(.10f, .08f, .22f)),
        new Edit(AppearanceSlider.HandSize, "*Hand", scale: V(.12f, .12f, .12f)),
        new Edit(AppearanceSlider.HeadSize, HeadBone, scale: V(.06f, .06f, .06f))
    };

    /// <summary>
    /// 몸의 한 구간을 굵게 하거나 가늘게 한다. 첫 뼈에 배율을 주고 끝 뼈에서 되돌려, 길이와 손발 크기는 그대로 둔다.
    /// </summary>
    private readonly struct Segment
    {
        public readonly AppearanceSlider Slider;
        public readonly Vector3 Scale;
        public readonly string First;
        public readonly string[] Inner, Ends;

        public Segment(AppearanceSlider slider, Vector3 scale, string first, string inner, string ends)
        {
            Slider = slider;
            Scale = scale;
            First = first;
            Inner = inner.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            Ends = ends.Split(' ');
        }
    }

    private static readonly Segment[] Segments =
    {
        new Segment(AppearanceSlider.WaistSize, V(.19f, 0, .24f), "abdomenLower", "abdomenUpper", "chestLower"),
        new Segment(AppearanceSlider.ChestSize, V(.11f, 0, .18f), "chestLower", "chestUpper", "*Collar neckLower"),
        new Segment(AppearanceSlider.ArmThickness, V(.24f, .24f, .24f), "*ShldrBend",
            "*ShldrTwist *ForearmBend *ForearmTwist", "*Hand"),
        new Segment(AppearanceSlider.LegThickness, V(.22f, 0, .22f), "*ThighBend", "*ThighTwist *Shin", "*Foot"),
        new Segment(AppearanceSlider.HipSize, V(.12f, 0, .16f), "pelvis", "", "*ThighBend"),
        new Segment(AppearanceSlider.CalfSize, V(.18f, 0, .18f), "*Shin", "", "*Foot"),
        new Segment(AppearanceSlider.ForearmSize, V(0, .2f, .2f), "*ForearmBend", "*ForearmTwist", "*Hand")
    };

    /// <summary>원본 모델은 보디빌더에 가까우므로, 슬라이더 0이 평범한 선수의 몸이 되도록 기준을 옮긴다.</summary>
    private static float AmountOf(CharacterAppearance appearance, AppearanceSlider slider) => appearance.GetSlider(slider) + slider switch
    {
        AppearanceSlider.ShoulderWidth => -.55f,
        AppearanceSlider.NeckThickness => -.75f,
        AppearanceSlider.ChestSize => -.65f,
        AppearanceSlider.ArmThickness => -.75f,
        AppearanceSlider.LegThickness => -.35f,
        _ => 0f
    };

    private sealed class Bone
    {
        public Transform Transform;
        public float Side; // -1 왼쪽, 1 오른쪽, 0 가운데
        public bool Turns;
        public Vector3 RestPosition, RestScale;
        public Quaternion RestRotation;
        public readonly List<Edit> Edits = new List<Edit>();
        public readonly List<SegmentLink> Links = new List<SegmentLink>();
    }

    private readonly struct SegmentLink
    {
        public readonly AppearanceSlider Slider;
        public readonly Vector3 Scale;
        public readonly bool Grows, Restores;

        public SegmentLink(Segment segment, bool grows, bool restores)
        {
            Slider = segment.Slider;
            Scale = segment.Scale;
            Grows = grows;
            Restores = restores;
        }
    }

    /// <summary>
    /// 표정 애니메이션이 없는데도 Humanoid 재생이 턱을 벌리고 눈을 돌려 놓는 뼈. 매 프레임 원래 회전으로 되돌린다.
    /// </summary>
    private static readonly string[] StillBones = { "lowerJaw", "lEye", "rEye" };

    private readonly List<(Transform bone, Quaternion rest)> stillBones = new List<(Transform, Quaternion)>();
    private readonly List<Bone> bones = new List<Bone>();
    private readonly Transform body;
    private readonly Vector3 bodyRestScale;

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

        var byName = new Dictionary<string, Bone>();
        var missing = new List<string>();
        foreach (Edit edit in Edits)
            foreach (Bone bone in Resolve(edit.Bones))
                bone.Edits.Add(edit);
        foreach (Bone bone in bones)
            bone.Turns = bone.Edits.Exists(edit => edit.Turn != Vector3.zero);
        foreach (Segment segment in Segments)
        {
            foreach (Bone bone in Resolve(segment.First))
                bone.Links.Add(new SegmentLink(segment, grows: true, restores: false));
            foreach (Bone bone in Resolve(segment.Inner))
                bone.Links.Add(new SegmentLink(segment, grows: false, restores: false));
            foreach (Bone bone in Resolve(segment.Ends))
                bone.Links.Add(new SegmentLink(segment, grows: false, restores: true));
        }
        foreach (string name in StillBones)
        {
            if (transforms.TryGetValue(name, out Transform still))
                stillBones.Add((still, still.localRotation));
            else
                missing.Add(name);
        }
        MissingBones = missing;
        Head = transforms.TryGetValue(HeadBone, out Transform head) ? head : null;

        List<Bone> Resolve(params string[] patterns)
        {
            var found = new List<Bone>();
            foreach (string pattern in patterns)
            {
                if (pattern[0] == '*')
                {
                    Find("l" + pattern.Substring(1), -1f, found);
                    Find("r" + pattern.Substring(1), 1f, found);
                }
                else
                {
                    Find(pattern, 0f, found);
                }
            }
            return found;
        }

        void Find(string name, float side, List<Bone> found)
        {
            if (!byName.TryGetValue(name, out Bone bone))
            {
                if (!transforms.TryGetValue(name, out Transform target))
                {
                    if (!missing.Contains(name)) missing.Add(name);
                    return;
                }
                bone = new Bone
                {
                    Transform = target,
                    Side = side,
                    RestPosition = target.localPosition,
                    RestScale = target.localScale,
                    RestRotation = target.localRotation
                };
                byName.Add(name, bone);
                bones.Add(bone);
            }
            found.Add(bone);
        }
    }

    public void Apply(CharacterAppearance appearance)
    {
        float height = 1f + .05f * appearance.GetSlider(AppearanceSlider.BodyHeight);
        float build = 1f + .09f * appearance.GetSlider(AppearanceSlider.BodyBuild);
        body.localScale = Vector3.Scale(bodyRestScale, new Vector3(height * build, height, height * build));

        foreach (Bone bone in bones)
        {
            Vector3 move = Vector3.zero, turn = Vector3.zero, scale = Vector3.one;
            foreach (Edit edit in bone.Edits)
            {
                float amount = AmountOf(appearance, edit.Slider);
                move += edit.Move * amount;
                turn += edit.Turn * amount;
                scale = Vector3.Scale(scale, Vector3.one + edit.Scale * amount);
            }

            if (bone.Side != 0f)
            {
                move.x *= bone.Side;
                turn.y *= -bone.Side;
                turn.z *= bone.Side;
            }

            Vector3 position = bone.RestPosition + move;
            foreach (SegmentLink link in bone.Links)
            {
                Vector3 growth = Vector3.one + link.Scale * AmountOf(appearance, link.Slider);
                var inverse = new Vector3(1f / growth.x, 1f / growth.y, 1f / growth.z);
                if (link.Grows)
                    scale = Vector3.Scale(scale, growth);
                else
                    position = Vector3.Scale(position, inverse);
                if (link.Restores)
                    scale = Vector3.Scale(scale, inverse);
            }
            bone.Transform.localPosition = position;
            bone.Transform.localScale = Vector3.Scale(bone.RestScale, scale);
            // 목·머리·팔다리처럼 Animator가 돌리는 뼈의 회전은 건드리지 않는다.
            if (bone.Turns)
                bone.Transform.localRotation = bone.RestRotation * Quaternion.Euler(turn);
        }
    }

    /// <summary>Animator가 포즈를 쓴 뒤(LateUpdate)에 부른다.</summary>
    public void HoldFaceStill()
    {
        foreach ((Transform bone, Quaternion rest) in stillBones)
            bone.localRotation = rest;
    }

    private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
}
