using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components;

namespace KuaforRandevu.Components.Account;

/// <summary>Oturum sayfalarında (statik sunucu işlemesi) güvenli yönlendirme yapar.</summary>
internal sealed class IdentityRedirectManager(NavigationManager navigationManager)
{
    [DoesNotReturn]
    public void RedirectTo(string? uri)
    {
        uri ??= "";

        // Açık yönlendirmeyi engelle: yalnızca uygulama içi göreli adresler kabul edilir.
        if (!Uri.IsWellFormedUriString(uri, UriKind.Relative) || uri.StartsWith("//", StringComparison.Ordinal))
            uri = navigationManager.ToBaseRelativePath(uri);

        // Statik işlemede NavigateTo bir NavigationException fırlatır ve çatı bunu yönlendirmeye çevirir.
        navigationManager.NavigateTo(uri);
        throw new InvalidOperationException($"{nameof(IdentityRedirectManager)} yalnızca statik işlemede kullanılabilir.");
    }
}
