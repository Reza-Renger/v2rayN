using System.Globalization;
using System.Text.RegularExpressions;

namespace ServiceLib.Tests.Resx;

public class SouthAzerbaijaniTests
{
    [Test]
    public async Task EveryTextIsTranslatedAndKeepsItsPlaceholders()
    {
        var culture = new CultureInfo(Global.SouthAzerbaijani);
        await ResUI.ResourceManager.GetString("GbPsiphon", culture)!.Should().BeEqualTo("سایفون");

        var english = ResUI.ResourceManager.GetResourceSet(CultureInfo.InvariantCulture, true, true)!;
        var differences = english.Cast<System.Collections.DictionaryEntry>()
            .Where(t => t.Value is string)
            .Where(t => Placeholders((string)t.Value!) != Placeholders(ResUI.ResourceManager.GetString((string)t.Key, culture)!))
            .Select(t => t.Key);
        await string.Join(", ", differences).Should().BeEqualTo(string.Empty);

        await ResUI.ResourceManager.GetString("GbPsiphon", new CultureInfo("az"))!.Should().BeEqualTo("Psiphon");
    }

    private static string Placeholders(string text)
    {
        return string.Join(",", Regex.Matches(text, @"\{\d+").Select(t => t.Value).Distinct().Order());
    }
}
