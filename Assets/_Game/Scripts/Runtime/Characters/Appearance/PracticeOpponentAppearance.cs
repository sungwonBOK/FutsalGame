using UnityEngine;

/// <summary>오프라인 연습의 AI 상대에게 매번 다른 예시 얼굴과 빨간 팀 유니폼을 입힌다.</summary>
[RequireComponent(typeof(CharacterAppearanceView))]
public sealed class PracticeOpponentAppearance : MonoBehaviour
{
    private void Start()
    {
        var view = GetComponent<CharacterAppearanceView>();
        view.Apply(AppearancePresets.CreateStarter(Random.Range(0, AppearancePresets.StarterCount)));
        view.SetTeamKit(blueTeam: false);
    }
}
