using System.Text.RegularExpressions;
using Avalonia.Data.Converters;
using v2rayN.Desktop.Controls;

namespace v2rayN.Desktop.Converters;

/// <summary>
/// Grades a latency. Accepts the raw number as well as the texts shown while a test runs.
/// </summary>
public static class PingConverter
{
    private const int GoodLimit = 300;
    private const int FairLimit = 800;

    public static readonly FuncValueConverter<object?, bool> IsGood = new(value => Parse(value) is > 0 and <= GoodLimit);
    public static readonly FuncValueConverter<object?, bool> IsFair = new(value => Parse(value) is > GoodLimit and <= FairLimit);
    public static readonly FuncValueConverter<object?, bool> IsPoor = new(value => Parse(value) is < 0 or > FairLimit);
    public static readonly FuncValueConverter<object?, string?> ToText = new(Describe);

    private static string? Describe(object? value)
    {
        return Parse(value) switch
        {
            > 0 and var delay => $"{delay} ms",
            < 0 => ResUI.GbNoResponse,
            _ => value?.ToString()
        };
    }

    private static int? Parse(object? value)
    {
        var text = value?.ToString();
        if (text.IsNullOrEmpty())
        {
            return null;
        }
        if (text == ResUI.GbNoResponse)
        {
            return -1;
        }
        return int.TryParse(text.Split(' ')[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var delay)
            ? delay
            : null;
    }
}

/// <summary>
/// Texts of the rows in the servers, subscriptions and rules lists.
/// </summary>
public static partial class RowText
{
    public static readonly FuncValueConverter<ProfileItemModel?, string?> Server = new(DescribeServer);
    public static readonly FuncValueConverter<SubItem?, string?> Subscription = new(DescribeSubscription);
    public static readonly FuncValueConverter<RoutingItemModel?, string?> Rule = new(DescribeRule);
    public static readonly FuncValueConverter<RulesItemModel?, string?> RuleItem = new(DescribeRuleItem);
    public static readonly FuncValueConverter<string?, string?> Upper = new(text => text?.ToUpper(CultureInfo.CurrentUICulture));
    public static readonly FuncValueConverter<IReadOnlyList<double>?, string?> Mbps = new(values => TrafficChart.ToMbps(values is { Count: > 0 } ? values[values.Count - 1] : 0));
    public static readonly FuncValueConverter<ProfileItemModel?, string?> Address = new(DescribeAddress);
    public static readonly FuncValueConverter<string?, string?> Speed = new(DescribeSpeed);

    /// <summary>
    /// The built-in rule sets are named in Chinese with a Latin name in parentheses; shows only the latter.
    /// </summary>
    public static readonly FuncValueConverter<string?, string?> ReadableName =
        new(text => text is null ? null : BuiltInNameRegex().Replace(text, "$1"));

    [GeneratedRegex(@"\S*[\u4e00-\u9fff]\S*?\(([^()]+)\)")]
    private static partial Regex BuiltInNameRegex();

    private static string? DescribeServer(ProfileItemModel? item)
    {
        if (item is null)
        {
            return null;
        }
        return Join(DescribeAddress(item), item.Network, item.StreamSecurity, item.SubRemarks);
    }

    private static string? DescribeAddress(ProfileItemModel? item)
    {
        return item is null || item.Address.IsNullOrEmpty() ? null : item.Port > 0 ? $"{item.Address}:{item.Port}" : item.Address;
    }

    private static string? DescribeSubscription(SubItem? item)
    {
        if (item is null)
        {
            return null;
        }
        // The full address usually carries a private token.
        var host = Uri.TryCreate(item.Url, UriKind.Absolute, out var uri) ? uri.Host : null;
        var schedule = item.AutoUpdateInterval > 0
            ? string.Format(ResUI.GbAutoUpdate, item.AutoUpdateInterval)
            : ResUI.GbAutoUpdateOff;
        return Join(host, schedule);
    }

    private static string? DescribeRule(RoutingItemModel? item)
    {
        return item is null ? null : Join(string.Format(ResUI.GbRuleCount, item.RuleNum), item.Url);
    }

    private static string? DescribeRuleItem(RulesItemModel? item)
    {
        return item is null ? null : Join(item.RuleTypeName, item.Domains, item.Ips, item.Port, item.Protocols, item.Network, item.InboundTags);
    }

    private static string? DescribeSpeed(string? speed)
    {
        return decimal.TryParse(speed, NumberStyles.Number, CultureInfo.InvariantCulture, out _) ? $"{speed} MB/s" : speed;
    }

    private static string Join(params string?[] parts)
    {
        return string.Join(" · ", parts.Where(t => t.IsNotEmpty()));
    }
}
