using KuaforRandevu.Data;
using KuaforRandevu.Models;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Services;

/// <summary>Hizmet ve çalışan listesini veritabanından okur.</summary>
public sealed class CatalogService(IDbContextFactory<AppDbContext> dbFactory)
{
    public async Task<IReadOnlyList<ServiceItem>> GetActiveServicesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var services = await db.Services.AsNoTracking()
            .Where(service => service.IsActive)
            .OrderBy(service => service.Id)
            .ToListAsync(cancellationToken);
        return services.Select(ToItem).ToList();
    }

    public async Task<IReadOnlyList<EmployeeItem>> GetEmployeesAsync(CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var employees = await db.Employees.AsNoTracking()
            .OrderBy(employee => employee.Id)
            .Select(employee => new
            {
                employee.Id,
                employee.FullName,
                employee.Title,
                employee.Image,
                employee.Bio,
                employee.Years,
                ServiceIds = employee.Skills
                    .Where(skill => skill.Service.IsActive)
                    .Select(skill => skill.ServiceId)
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return employees
            .Select(employee => new EmployeeItem(
                employee.Id,
                employee.FullName,
                employee.Title,
                employee.Image,
                employee.Bio,
                employee.Years,
                employee.ServiceIds.ToHashSet()))
            .ToList();
    }

    internal static ServiceItem ToItem(SalonService service) => new(
        service.Id,
        service.Name,
        service.Category,
        service.Description,
        service.DurationMinutes,
        service.Price,
        service.Image,
        service.Tag,
        service.IsActive);
}
