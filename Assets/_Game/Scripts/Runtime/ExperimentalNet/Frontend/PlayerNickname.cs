using System.Text;
using UnityEngine;

/// <summary>대기실과 경기 소개에 표시할 내 닉네임. 이 기기에 저장한다.</summary>
public static class PlayerNickname
{
    public const int MaximumLength = 12;
    private const string Key = "futsal.nickname";

    public static string Load()
    {
        string saved = Clean(PlayerPrefs.GetString(Key, string.Empty));
        if (saved.Length > 0)
            return saved;

        string generated = "선수" + Random.Range(1000, 10000);
        PlayerPrefs.SetString(Key, generated);
        PlayerPrefs.Save();
        return generated;
    }

    /// <summary>정리한 이름이 비어 있으면 저장하지 않고 기존 이름을 유지한다.</summary>
    public static string Save(string value)
    {
        string cleaned = Clean(value);
        if (cleaned.Length == 0)
            return Load();

        PlayerPrefs.SetString(Key, cleaned);
        PlayerPrefs.Save();
        return cleaned;
    }

    /// <summary>제어 문자와 겹친 공백을 없애고 길이를 제한한다. 다른 플레이어가 보낸 이름에도 쓴다.</summary>
    public static string Clean(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var result = new StringBuilder(MaximumLength);
        foreach (char character in value.Trim())
        {
            if (result.Length == MaximumLength)
                break;
            if (char.IsControl(character) || char.IsSurrogate(character))
                continue;
            if (char.IsWhiteSpace(character))
            {
                if (result.Length > 0 && result[result.Length - 1] != ' ')
                    result.Append(' ');
                continue;
            }
            result.Append(character);
        }
        return result.ToString().Trim();
    }
}
