namespace KuaforRandevu.Services;

/// <summary>Salonun yerel saati. Testlerde sabit bir saat verilebilmesi için <see cref="TimeProvider"/> kullanır.</summary>
public sealed class SalonClock(TimeProvider time)
{
    public DateTime Now => time.GetLocalNow().DateTime;

    public DateOnly Today => DateOnly.FromDateTime(Now);
}
