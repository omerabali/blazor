using System.Security.Claims;
using KuaforRandevu.Data;
using Microsoft.AspNetCore.Components.Authorization;

namespace KuaforRandevu.Services;

/// <summary>Sunucuda doğrulanmış oturumdan okunan kullanıcı bilgisi. İstemciden gelen kimlik bilgisine güvenilmez.</summary>
public sealed record UserContext(string? UserId, string? UserName, IReadOnlySet<string> Roles)
{
    public static UserContext Anonymous { get; } = new(null, null, new HashSet<string>());

    public bool IsAuthenticated => UserId is not null;
    public bool IsCustomer => Roles.Contains(Data.Roles.Customer);
    public bool IsEmployee => Roles.Contains(Data.Roles.Employee);
    public bool IsAdmin => Roles.Contains(Data.Roles.Admin);

    /// <summary>Randevu alma düğmeleri ziyaretçiye ve müşteriye gösterilir; personel hesabıyla randevu alınmaz.</summary>
    public bool CanBook => !IsAuthenticated || IsCustomer;
}

public interface ICurrentUser
{
    Task<UserContext> GetAsync();
}

public sealed class CurrentUser(AuthenticationStateProvider authenticationState) : ICurrentUser
{
    public async Task<UserContext> GetAsync()
    {
        var state = await authenticationState.GetAuthenticationStateAsync();
        var principal = state.User;
        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        if (principal.Identity?.IsAuthenticated != true || string.IsNullOrEmpty(userId))
            return UserContext.Anonymous;

        var roles = principal.FindAll(ClaimTypes.Role).Select(claim => claim.Value).ToHashSet(StringComparer.Ordinal);
        return new UserContext(userId, principal.Identity.Name, roles);
    }
}
