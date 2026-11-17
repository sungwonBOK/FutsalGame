using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 킥오프·득점·경기 종료 때 선수와 공을 시작 위치로 되돌린다.
/// 리셋 대상 선수 목록(시작 위치 포함)을 들고 있고, 각 선수의 상태 리셋은 <see cref="MatchReset"/>에 맡긴다.
/// 경기 흐름(언제 리셋할지)은 <see cref="GameManager"/>가 정한다.
/// </summary>
public sealed class KickoffResetter
{
    /// <summary>리셋 대상 선수와 그 시작 위치. 오프라인은 씬 배치분, 온라인은 스폰된 선수들이 등록된다.</summary>
    private readonly struct RegisteredCharacter
    {
        public readonly Transform Target;
        public readonly Vector3 StartPosition;
        public readonly Quaternion StartRotation;

        public RegisteredCharacter(Transform target, Vector3 startPosition, Quaternion startRotation)
        {
            Target = target;
            StartPosition = startPosition;
            StartRotation = startRotation;
        }
    }

    private readonly List<RegisteredCharacter> characters = new List<RegisteredCharacter>();
    private readonly Rigidbody ball;
    private readonly Collider ballCollider;
    private readonly BallController ballController;
    private Vector3 ballStart;

    public KickoffResetter(Rigidbody ball)
    {
        this.ball = ball;
        if (ball != null)
        {
            ballCollider = ball.GetComponent<Collider>();
            ballController = ball.GetComponent<BallController>();
        }
    }

    public int RegisteredCount => characters.Count;

    /// <summary>공이 이 프로세스에서 바뀌어도 되는지. 공 컨트롤러가 없으면(테스트·단순 씬) 항상 true.</summary>
    public bool BallHasAuthority => ballController == null || ballController.HasAuthority;

    /// <summary>지금 공 위치를 리셋 위치로 기억한다(씬 시작 때 한 번).</summary>
    public void CaptureBallStart()
    {
        if (ball != null)
            ballStart = ball.position;
    }

    /// <summary>현재 위치를 시작 위치로 삼아 등록한다(씬 배치 캐릭터용).</summary>
    public void Register(Transform target)
    {
        if (target != null)
            Register(target, target.position, target.rotation);
    }

    /// <summary>리셋 대상으로 등록한다. 같은 선수를 다시 등록하면 무시한다.</summary>
    public void Register(Transform target, Vector3 startPosition, Quaternion startRotation)
    {
        if (target == null) return;

        for (int i = 0; i < characters.Count; i++)
            if (characters[i].Target == target) return;

        characters.Add(new RegisteredCharacter(target, startPosition, startRotation));
    }

    public void Unregister(Transform target)
    {
        if (target == null) return;

        for (int i = characters.Count - 1; i >= 0; i--)
            if (characters[i].Target == target)
                characters.RemoveAt(i);
    }

    /// <summary>등록된 모든 선수를 시작 위치로 되돌리고 킥오프 상태 리셋을 적용한다.</summary>
    public void ResetCharacters()
    {
        for (int i = characters.Count - 1; i >= 0; i--)
        {
            RegisteredCharacter entry = characters[i];
            if (entry.Target == null)
            {
                characters.RemoveAt(i); // 파괴된(디스폰된) 선수 정리
                continue;
            }
            ResetCharacter(entry.Target, entry.StartPosition, entry.StartRotation);
        }
    }

    /// <summary>등록된 모든 선수에게 상태 리셋만 적용한다(위치는 건드리지 않는다).</summary>
    public void ApplyToAll(MatchResetScope scope)
    {
        for (int i = characters.Count - 1; i >= 0; i--)
        {
            Transform target = characters[i].Target;
            if (target == null)
            {
                characters.RemoveAt(i);
                continue;
            }
            MatchReset.Apply(target.gameObject, scope);
        }
    }

    /// <summary>공을 소유 해제하고 시작 위치로 되돌린다(속도 0).</summary>
    public void ResetBall()
    {
        if (ball == null || !BallHasAuthority)
            return;

        if (ballController != null)
        {
            ballController.ResetTo(ballStart, ball.rotation);
            return;
        }

        PlayerBallHandler.ClearPossession();
        if (ballCollider != null) ballCollider.enabled = true;
        ball.isKinematic = false;
        ball.linearVelocity = Vector3.zero;
        ball.angularVelocity = Vector3.zero;
        ball.position = ballStart;
        ball.transform.position = ballStart;
    }

    /// <summary>아무도 갖지 않은 공이 높이 제한을 벗어나면 시작 위치로 되돌린다(수평 경계는 코트 벽이 처리).</summary>
    public void EnforceBallHeightLimits(float minHeight, float maxHeight)
    {
        if (ball == null || !BallHasAuthority || PlayerBallHandler.CurrentOwner != null)
            return;

        float height = ball.position.y;
        if (height < minHeight || height > maxHeight)
            ResetBall();
    }

    private static void ResetCharacter(Transform t, Vector3 pos, Quaternion rot)
    {
        // 네트워크 선수는 이동 권한이 소유자에게 있으므로 여기서 직접 옮기면 곧 덮어써진다.
        // 소유자에게 이동을 지시하고, 소유자 쪽 상태(스태미나, 쿨다운 등)도 소유자가 같은 리셋을 실행한다.
        if (!TryRelayKickoffReset(t, pos, rot))
            ApplyTransformReset(t, pos, rot);

        MatchReset.Apply(t.gameObject, MatchResetScope.Kickoff);
    }

    private static bool TryRelayKickoffReset(Transform t, Vector3 pos, Quaternion rot)
    {
        if (!t.TryGetComponent(out IKickoffResetRelay relay))
            return false;
        try
        {
            return relay.TryRequestKickoffReset(pos, rot);
        }
        catch (Exception error)
        {
            // 지시가 실패하면 적어도 이 화면에서는 시작 위치로 되돌린다.
            Debug.LogException(error, t);
            return false;
        }
    }

    private static void ApplyTransformReset(Transform t, Vector3 pos, Quaternion rot)
    {
        Rigidbody rb = t.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        t.position = pos;
        t.rotation = rot;
    }
}
