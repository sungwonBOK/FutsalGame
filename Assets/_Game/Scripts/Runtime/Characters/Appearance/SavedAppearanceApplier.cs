using UnityEngine;

/// <summary>오프라인 연습에서 내가 조종하는 캐릭터에 저장된 외형과 파란 팀 유니폼을 입힌다.</summary>
[RequireComponent(typeof(CharacterAppearanceView))]
public sealed class SavedAppearanceApplier : MonoBehaviour
{
    private void OnEnable()
    {
        AppearanceStorage.Saved += Apply;
        Apply();
    }

    private void OnDisable() => AppearanceStorage.Saved -= Apply;

    private void Apply()
    {
        var view = GetComponent<CharacterAppearanceView>();
        view.Apply(AppearanceStorage.Load());
        view.SetTeamKit(blueTeam: true);
    }
}
