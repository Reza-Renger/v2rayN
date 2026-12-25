namespace v2rayN.Desktop.Common;

/// <summary>
/// Direction of the language the app was started in; a changed language only applies after a restart.
/// </summary>
public static class Rtl
{
    public static bool IsRightToLeft { get; } =
        CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft || CultureInfo.CurrentUICulture.Name == Global.SouthAzerbaijani;

    public static FlowDirection Flow => IsRightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
