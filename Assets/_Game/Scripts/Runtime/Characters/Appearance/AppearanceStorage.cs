using System;
using UnityEngine;

/// <summary>이 기기에서 쓰는 내 캐릭터 외형을 저장하고 불러온다.</summary>
public static class AppearanceStorage
{
    public const string Key = "futsal.appearance";

    /// <summary>외형을 새로 저장했을 때. 이미 화면에 나와 있는 내 캐릭터가 다시 적용하는 데 쓴다.</summary>
    public static event Action Saved;

    public static CharacterAppearance Load()
    {
        string stored = PlayerPrefs.GetString(Key, "");
        if (stored.Length > 0)
        {
            try
            {
                if (CharacterAppearance.TryDecode(Convert.FromBase64String(stored), out CharacterAppearance saved))
                    return saved;
            }
            catch (FormatException)
            {
                // 손상된 값은 아래에서 기본 얼굴로 대신한다.
            }
            Debug.LogWarning("[AppearanceStorage] 저장된 외형을 읽을 수 없어 기본 외형을 사용합니다.");
        }
        return AppearancePresets.CreateStarter(0);
    }

    public static void Save(CharacterAppearance appearance)
    {
        PlayerPrefs.SetString(Key, Convert.ToBase64String(appearance.Encode()));
        PlayerPrefs.Save();
        Saved?.Invoke();
    }
}
