using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace KuaforRandevu.Data;

public static class DatabasePaths
{
    public const string DefaultConnection = "Data Source=App_Data/kuafor.db";

    /// <summary>SQLite dosya yolunu, uygulamanın çalıştırıldığı klasöre değil proje (content root) klasörüne göre çözer.</summary>
    public static string Resolve(string connectionString, string contentRoot)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (builder.DataSource != ":memory:" && !Path.IsPathRooted(builder.DataSource))
            builder.DataSource = Path.GetFullPath(Path.Combine(contentRoot, builder.DataSource));

        var folder = Path.GetDirectoryName(builder.DataSource);
        if (!string.IsNullOrEmpty(folder))
            Directory.CreateDirectory(folder);

        return builder.ToString();
    }

    public static string FilePath(string connectionString) => new SqliteConnectionStringBuilder(connectionString).DataSource;
}

/// <summary>"dotnet ef migrations add" gibi tasarım zamanı komutları için bağlam fabrikası.</summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = DatabasePaths.Resolve(DatabasePaths.DefaultConnection, Directory.GetCurrentDirectory());
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        return new AppDbContext(options);
    }
}
