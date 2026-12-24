namespace ServiceLib.Tests.Common;

public class SearchTextTests
{
    [Test]
    [Arguments("ams", true)]
    [Arguments("  02 amsterdam ", true)]
    [Arguments("example.com", true)]
    [Arguments("berlin", false)]
    [Arguments("amsterdam berlin", false)]
    [Arguments("", true)]
    public async Task Matches_NeedsEveryWord(string query, bool expected)
    {
        await SearchText.Matches(query, "NL-Amsterdam-02", "nl.example.com").Should().BeEqualTo(expected);
    }

    [Test]
    public async Task Matches_TreatsArabicAndPersianLettersAlike()
    {
        await SearchText.Matches("\u0643\u0627\u0646\u06A9\u0634\u0646", "\u06A9\u0627\u0646\u06A9\u0634\u0646 6", null).Should().BeTrue();
    }
}
