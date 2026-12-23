using KuaforRandevu.Components.Account;

namespace KuaforRandevu.Tests;

public class ReturnUrlTests
{
    [Theory]
    [InlineData("/my-appointments", "my-appointments")]
    [InlineData("appointments/new", "appointments/new")]
    [InlineData("/staff/calendar?hafta=2027-01-04", "staff/calendar?hafta=2027-01-04")]
    [InlineData("services?kategori=Saç", "services?kategori=Saç")]
    [InlineData("my-appointments?not=a:b", "my-appointments?not=a:b")]
    public void Uygulama_ici_adresler_kabul_edilir(string input, string expected) =>
        Assert.Equal(expected, ReturnUrls.Sanitize(input));

    [Theory]
    [InlineData("https://kotu.example/giris")]
    [InlineData("//kotu.example")]
    [InlineData("/\\kotu.example")]
    [InlineData("http:kotu.example")]
    [InlineData("javascript:alert(1)")]
    [InlineData("/x:y")]
    [InlineData("my-appointments\r\nSet-Cookie: x=1")]
    [InlineData("Account/Login")]
    [InlineData("/Account/Logout")]
    [InlineData("/")]
    [InlineData("")]
    [InlineData(null)]
    public void Dis_ve_oturum_adresleri_reddedilir(string? input) =>
        Assert.Null(ReturnUrls.Sanitize(input));
}
