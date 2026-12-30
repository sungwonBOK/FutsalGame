using System.Collections.Generic;
using UnityEngine;

public enum P2pPresentationAction : byte
{
    Punch = 1,
    CrossPunch = 2,
    Tackle = 3,
    Grab = 4,
    Block = 5
}

public enum P2pPresentationCancelStyle : byte
{
    Immediate = 1,
    BlendOut = 2
}

public readonly struct P2pPresentationProfile
{
    public float ClipStartOffset { get; }
    public bool CanFake { get; }
    public P2pPresentationCancelStyle CancelStyle { get; }

    public P2pPresentationProfile(float clipStartOffset, bool canFake, P2pPresentationCancelStyle cancelStyle)
    {
        ClipStartOffset = Mathf.Max(0f, clipStartOffset);
        CanFake = canFake;
        CancelStyle = cancelStyle;
    }
}

public readonly struct P2pPresentationRequest
{
    public uint ActionId { get; }
    public P2pPresentationAction Action { get; }
    public Vector3 AttackerOrigin { get; }

    public P2pPresentationRequest(uint actionId, P2pPresentationAction action, Vector3 attackerOrigin)
    {
        ActionId = actionId;
        Action = action;
        AttackerOrigin = attackerOrigin;
    }
}

public static class P2pPresentationProfiles
{
    public static P2pPresentationProfile Get(P2pPresentationAction action)
    {
        switch (action)
        {
            case P2pPresentationAction.Punch:
            case P2pPresentationAction.CrossPunch:
            case P2pPresentationAction.Tackle:
            case P2pPresentationAction.Grab:
                return new P2pPresentationProfile(0f, canFake: true, P2pPresentationCancelStyle.BlendOut);
            case P2pPresentationAction.Block:
                return new P2pPresentationProfile(0f, canFake: false, P2pPresentationCancelStyle.Immediate);
            default:
                return default;
        }
    }
}

public static class P2pPresentationRouting
{
    public static P2pPresentationAction FromCombat(CombatActionKind action)
    {
        switch (action)
        {
            case CombatActionKind.Punch: return P2pPresentationAction.Punch;
            case CombatActionKind.CrossPunch: return P2pPresentationAction.CrossPunch;
            case CombatActionKind.SlideTackle: return P2pPresentationAction.Tackle;
            default: return P2pPresentationAction.Grab;
        }
    }

    /// <summary>P2P 연출 동작을 애니메이터 포즈로 바꾼다. 알 수 없는 값(손상·새 버전 패킷)은 false.</summary>
    public static bool TryGetPose(P2pPresentationAction action, out CharacterActionPose pose)
    {
        switch (action)
        {
            case P2pPresentationAction.Punch: pose = CharacterActionPose.Punch; return true;
            case P2pPresentationAction.CrossPunch: pose = CharacterActionPose.CrossPunch; return true;
            case P2pPresentationAction.Tackle: pose = CharacterActionPose.Tackle; return true;
            case P2pPresentationAction.Grab: pose = CharacterActionPose.Grab; return true;
            case P2pPresentationAction.Block: pose = CharacterActionPose.Block; return true;
            default: pose = default; return false;
        }
    }
}

/// <summary>
/// Keeps local cross-peer combat presentation idempotent.
/// </summary>
public sealed class P2pPresentationDispatcher : MonoBehaviour
{
    private readonly Dictionary<uint, P2pPresentationProfile> presented = new Dictionary<uint, P2pPresentationProfile>();
    /// <summary>막기는 공격자가 매긴 번호로 오므로 이 선수가 매긴 동작 번호와 섞이지 않게 따로 기억한다.</summary>
    private readonly HashSet<uint> presentedBlocks = new HashSet<uint>();
    private readonly HashSet<uint> resolved = new HashSet<uint>();
    private readonly HashSet<uint> cancelled = new HashSet<uint>();
    private NetworkPlayerAgent playerAgent;

    private NetworkCombatReceiver Receiver => playerAgent != null ? playerAgent.CombatReceiver : null;

    private void Awake()
    {
        playerAgent = GetComponent<NetworkPlayerAgent>();
    }

    public bool TryPresent(P2pPresentationRequest request)
    {
        if (request.ActionId == 0)
            return false;

        if (request.Action == P2pPresentationAction.Block)
        {
            if (!presentedBlocks.Add(request.ActionId))
                return false;
            Play(request, P2pPresentationProfiles.Get(request.Action));
            return true;
        }

        if (presented.ContainsKey(request.ActionId) || cancelled.Contains(request.ActionId))
            return false;

        P2pPresentationProfile profile = P2pPresentationProfiles.Get(request.Action);
        presented.Add(request.ActionId, profile);
        Play(request, profile);
        return true;
    }

    public void MarkResolved(uint actionId)
    {
        if (actionId != 0)
            resolved.Add(actionId);
    }

    public bool TryCancel(uint actionId)
    {
        if (!presented.TryGetValue(actionId, out P2pPresentationProfile profile)
            || resolved.Contains(actionId)
            || !profile.CanFake)
        {
            return false;
        }

        cancelled.Add(actionId);
        Receiver?.CancelPresentation(profile.CancelStyle);
        return true;
    }

    private void Play(P2pPresentationRequest request, P2pPresentationProfile profile)
    {
        switch (request.Action)
        {
            case P2pPresentationAction.Punch:
            case P2pPresentationAction.CrossPunch:
            case P2pPresentationAction.Tackle:
            case P2pPresentationAction.Grab:
            case P2pPresentationAction.Block:
                Receiver?.PlayPresentation(request.Action, profile, request.AttackerOrigin);
                break;
        }
    }
}
