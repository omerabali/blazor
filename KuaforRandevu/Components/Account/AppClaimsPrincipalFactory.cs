using System.Security.Claims;
using KuaforRandevu.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace KuaforRandevu.Components.Account;

/// <summary>Oturum çerezine kullanıcının adını soyadını da ekler (menüde gösterilir).</summary>
internal sealed class AppClaimsPrincipalFactory(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    public const string FullNameClaim = "full_name";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        if (!string.IsNullOrWhiteSpace(user.FullName))
            identity.AddClaim(new Claim(FullNameClaim, user.FullName));
        return identity;
    }
}
