using NUnit.Framework;

public sealed class PlayerNicknameTests
{
    [TestCase(null, "")]
    [TestCase("   ", "")]
    [TestCase("  성원  ", "성원")]
    [TestCase("a \n\t b", "a b")]
    [TestCase("가나다라마바사아자차카타파하", "가나다라마바사아자차카타")]
    public void NamesAreTrimmedCollapsedAndLimited(string value, string expected)
    {
        Assert.That(PlayerNickname.Clean(value), Is.EqualTo(expected));
    }

    [Test]
    public void TheLongestKoreanNameFitsInTheNetworkField()
    {
        string longest = new string('힣', PlayerNickname.MaximumLength);

        // FixedString64Bytes는 UTF-8 61바이트까지 담는다.
        Assert.That(System.Text.Encoding.UTF8.GetByteCount(longest), Is.LessThanOrEqualTo(61));
    }
}
