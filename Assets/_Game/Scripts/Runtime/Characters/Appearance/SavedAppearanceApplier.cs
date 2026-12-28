using UnityEngine;

/// <summary>오프라인 연습에서 내가 조종하는 캐릭터에 저장된 외형을 입힌다.</summary>
[RequireComponent(typeof(CharacterAppearanceView))]
public sealed class SavedAppearanceApplier : MonoBehaviour
{
    private void OnEnable()
    {
        AppearanceStorage.Saved += Apply;
        Apply();
    }

    private void OnDisable() => AppearanceStorage.Saved -= Apply;

    private void Apply() => GetComponent<CharacterAppearanceView>().Apply(AppearanceStorage.Load());
}
