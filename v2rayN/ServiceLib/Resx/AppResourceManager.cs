using System.Globalization;
using System.Resources;

namespace ServiceLib.Resx;

/// <summary>
/// The build does not know the culture "az-Arab" and would not make a resource assembly for it, so these
/// texts are part of the main assembly and are chosen here.
/// </summary>
internal sealed class AppResourceManager()
    : ResourceManager("ServiceLib.Resx.ResUI", typeof(AppResourceManager).Assembly)
{
    private readonly ResourceManager _southAzerbaijani =
        new("ServiceLib.Resx.ResUISouthAzerbaijani", typeof(AppResourceManager).Assembly);

    public override string? GetString(string name, CultureInfo? culture)
    {
        return (culture ?? CultureInfo.CurrentUICulture).Name == Global.SouthAzerbaijani
            ? _southAzerbaijani.GetString(name, CultureInfo.InvariantCulture) ?? base.GetString(name, culture)
            : base.GetString(name, culture);
    }
}
