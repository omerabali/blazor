namespace KuaforRandevu.Components.Account;

internal static class ReturnUrls
{
    private static readonly char[] PathDelimiters = ['/', '?', '#'];

    /// <summary>
    /// Yalnızca uygulama içi göreli adresleri kabul eder. Başka siteye çıkan (//site, /\site, https://…),
    /// şema taşıyan (javascript:, http:site) ve oturum sayfalarına dönen adresler reddedilir.
    /// </summary>
    public static string? Sanitize(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        var value = url.Trim();
        if (value.StartsWith("//", StringComparison.Ordinal) || value.Contains('\\') || value.Any(char.IsControl))
            return null;

        value = value.TrimStart('/');
        if (value.Length == 0 || value.StartsWith("Account/", StringComparison.OrdinalIgnoreCase))
            return null;

        // İlk "/", "?" veya "#" işaretinden önce gelen ":" bir şemadır (javascript:, http:site).
        var colon = value.IndexOf(':');
        var delimiter = value.IndexOfAny(PathDelimiters);
        return colon >= 0 && (delimiter < 0 || colon < delimiter) ? null : value;
    }
}
