using System.Security.Cryptography;

namespace KuaforRandevu.Services;

/// <summary>Benzersiz randevu kodu üretir (ör. KFR-7KQ2MX). Karışabilecek 0/O ve 1/I harfleri kullanılmaz.</summary>
public static class AppointmentCodes
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    public const string Prefix = "KFR-";

    public static string Create() => Prefix + RandomNumberGenerator.GetString(Alphabet, 6);

    public static string Normalize(string? code) => (code ?? "").Trim().ToUpperInvariant();
}
