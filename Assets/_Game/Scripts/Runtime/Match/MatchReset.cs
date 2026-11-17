using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>선수 오브젝트의 <see cref="IMatchResettable"/> 컴포넌트를 모두 리셋한다.</summary>
public static class MatchReset
{
    private static readonly List<IMatchResettable> Buffer = new List<IMatchResettable>();

    /// <summary>
    /// 대상의 모든 리셋 컴포넌트를 같은 범위로 리셋한다. 한 컴포넌트가 예외를 던져도
    /// 로그를 남기고 나머지는 계속 리셋한다(킥오프 하나가 나머지 선수 상태를 망가뜨리지 않게).
    /// </summary>
    /// <returns>리셋하다 예외를 던진 컴포넌트 수.</returns>
    public static int Apply(GameObject target, MatchResetScope scope)
    {
        if (target == null)
            return 0;

        Buffer.Clear();
        target.GetComponents(Buffer);
        int failures = 0;
        // 리셋이 다른 오브젝트를 다시 리셋하더라도 공용 버퍼가 꼬이지 않게 복사본을 돈다.
        IMatchResettable[] resettables = Buffer.ToArray();
        Buffer.Clear();
        foreach (IMatchResettable resettable in resettables)
        {
            try
            {
                resettable.ResetForMatch(scope);
            }
            catch (Exception error)
            {
                failures++;
                Debug.LogException(error, resettable as UnityEngine.Object);
            }
        }

        return failures;
    }
}
