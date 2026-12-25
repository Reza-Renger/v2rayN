namespace ServiceLib.Handler;

/// <summary>
/// Builds the two-stage connection (this computer, entry server, exit server, internet).
/// The core services turn the chain into "detour" (sing-box) or "dialerProxy" (Xray).
/// </summary>
public static class ProxyChainHandler
{
    private const int StageCount = 2;

    public static bool IsEnabled(Config? config)
    {
        // Psiphon takes the place of the entry server while it is on.
        return PsiphonHandler.IsEnabled(config)
            ? PsiphonHandler.IsChained(config)
            : config?.ChainItem?.Enabled == true;
    }

    public static string GetEntryId(Config? config)
    {
        return PsiphonHandler.IsChained(config) ? PsiphonHandler.ServerId : config?.ChainItem?.EntryId ?? string.Empty;
    }

    /// <returns>The chain that ends at <paramref name="exit"/>, or the reason why there is none</returns>
    public static async Task<(ProfileItem? Node, string? Error)> ResolveAsync(Config config, ProfileItem exit)
    {
        var entry = await ConfigDbQuery.GetProfileItem(GetEntryId(config));
        return Build(entry, exit, AppManager.Instance.GetCoreType(exit, exit.ConfigType));
    }

    public static (ProfileItem? Node, string? Error) Build(ProfileItem? entry, ProfileItem exit, ECoreType preferredCore)
    {
        if (entry is null)
        {
            return (null, ResUI.GbChainNoEntry);
        }
        if (entry.IndexId == exit.IndexId)
        {
            return (null, ResUI.GbChainSameServer);
        }
        if (entry.ConfigType == EConfigType.Custom || exit.ConfigType == EConfigType.Custom)
        {
            return (null, ResUI.GbChainUnsupported);
        }
        if (entry.IndexId == PsiphonHandler.ServerId && PsiphonHandler.NeedsUdp(exit))
        {
            return (null, string.Format(ResUI.GbPsiphonNeedsTcp, exit.Remarks));
        }

        // One core has to speak both protocols.
        string? reason = null;
        foreach (var core in GetCores(preferredCore))
        {
            var errors = NodeValidator.Validate(entry, core).Errors
                .Concat(NodeValidator.Validate(exit, core).Errors)
                .ToList();
            if (errors.Count == 0)
            {
                return (CreateNode(entry, exit, core), null);
            }
            reason ??= errors[0];
        }
        return (null, $"{ResUI.GbChainUnsupported} {reason}");
    }

    /// <summary>
    /// The builder drops servers it cannot use; a chain with one stage left would connect without the other.
    /// </summary>
    public static bool IsComplete(ProfileItem node)
    {
        return Utils.String2List(node.GetProtocolExtra().ChildItems)?.Count == StageCount;
    }

    private static ECoreType[] GetCores(ECoreType preferredCore)
    {
        return preferredCore == ECoreType.sing_box
            ? [ECoreType.sing_box, ECoreType.Xray]
            : [ECoreType.Xray, ECoreType.sing_box];
    }

    private static ProfileItem CreateNode(ProfileItem entry, ProfileItem exit, ECoreType core)
    {
        var node = new ProfileItem
        {
            IndexId = $"inner-{Utils.GetGuid(false)}",
            ConfigType = EConfigType.ProxyChain,
            CoreType = core,
            Remarks = $"{entry.Remarks} → {exit.Remarks}",
        };
        node.SetProtocolExtra(node.GetProtocolExtra() with
        {
            GroupType = nameof(EConfigType.ProxyChain),
            // In the order the traffic passes them.
            ChildItems = string.Join(",", entry.IndexId, exit.IndexId),
        });
        return node;
    }
}
