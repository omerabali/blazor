namespace KuaforRandevu.Data;

public static class Roles
{
    public const string Customer = "Musteri";
    public const string Employee = "Calisan";
    public const string Admin = "Yonetici";

    public static readonly string[] All = [Customer, Employee, Admin];

    public static string DisplayName(string role) => role switch
    {
        Customer => "Müşteri",
        Employee => "Çalışan",
        Admin => "Yönetici",
        _ => role
    };
}
