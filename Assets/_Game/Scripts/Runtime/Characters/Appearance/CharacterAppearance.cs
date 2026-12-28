using System;

/// <summary>
/// 캐릭터 한 명의 외형 값. 모델이나 뼈를 알지 못하고 숫자만 담으므로 저장과 네트워크가 같은 바이트를 쓴다.
/// 슬라이더는 0~255이며 128이 원래 모습이다.
/// </summary>
public sealed class CharacterAppearance : IEquatable<CharacterAppearance>
{
    public const byte Neutral = 128;
    public const int MaxEncodedLength = 60;
    private const byte FormatVersion = 1;

    private readonly byte[] sliders = new byte[(int)AppearanceSlider.Count];
    private readonly byte[] choices = new byte[(int)AppearanceChoice.Count];

    public CharacterAppearance()
    {
        for (int i = 0; i < sliders.Length; i++)
            sliders[i] = Neutral;
    }

    public CharacterAppearance Clone()
    {
        var copy = new CharacterAppearance();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(CharacterAppearance other)
    {
        Array.Copy(other.sliders, sliders, sliders.Length);
        Array.Copy(other.choices, choices, choices.Length);
    }

    /// <summary>-1(최소) ~ 0(원래 모습) ~ 1(최대).</summary>
    public float GetSlider(AppearanceSlider slider)
    {
        int offset = sliders[(int)slider] - Neutral;
        return offset < 0 ? offset / 128f : offset / 127f;
    }

    public void SetSlider(AppearanceSlider slider, float value)
    {
        if (float.IsNaN(value))
            value = 0f;
        value = Math.Clamp(value, -1f, 1f);
        sliders[(int)slider] = (byte)(Neutral + (int)Math.Round(value * (value < 0f ? 128f : 127f)));
    }

    public int GetChoice(AppearanceChoice choice) => choices[(int)choice];

    public void SetChoice(AppearanceChoice choice, int index)
    {
        int count = AppearanceOptions.CountOf(choice);
        choices[(int)choice] = (byte)(index >= 0 && index < count ? index : 0);
    }

    public byte[] Encode()
    {
        var data = new byte[3 + choices.Length + sliders.Length];
        data[0] = FormatVersion;
        data[1] = (byte)choices.Length;
        Array.Copy(choices, 0, data, 2, choices.Length);
        data[2 + choices.Length] = (byte)sliders.Length;
        Array.Copy(sliders, 0, data, 3 + choices.Length, sliders.Length);
        return data;
    }

    /// <summary>
    /// 저장 파일이나 다른 플레이어가 보낸 바이트를 읽는다. 믿을 수 없는 입력이므로 범위를 벗어난 값은 기본값으로 바꾼다.
    /// 항목이 적은 예전 데이터는 없는 항목만 기본값으로 채운다.
    /// </summary>
    public static bool TryDecode(byte[] data, out CharacterAppearance appearance)
    {
        appearance = null;
        if (data == null || data.Length < 3 || data.Length > MaxEncodedLength || data[0] != FormatVersion)
            return false;

        int choiceCount = data[1];
        int sliderHeader = 2 + choiceCount;
        if (sliderHeader >= data.Length || sliderHeader + 1 + data[sliderHeader] != data.Length)
            return false;

        int sliderCount = data[sliderHeader];
        appearance = new CharacterAppearance();
        for (int i = 0; i < Math.Min(choiceCount, (int)AppearanceChoice.Count); i++)
            appearance.SetChoice((AppearanceChoice)i, data[2 + i]);
        Array.Copy(data, sliderHeader + 1, appearance.sliders, 0, Math.Min(sliderCount, appearance.sliders.Length));
        return true;
    }

    public bool Equals(CharacterAppearance other) =>
        other != null && sliders.AsSpan().SequenceEqual(other.sliders) && choices.AsSpan().SequenceEqual(other.choices);

    public override bool Equals(object other) => Equals(other as CharacterAppearance);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (byte value in sliders) hash.Add(value);
        foreach (byte value in choices) hash.Add(value);
        return hash.ToHashCode();
    }
}
