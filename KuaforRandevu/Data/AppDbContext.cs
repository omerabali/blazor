using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace KuaforRandevu.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<SalonService> Services => Set<SalonService>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<EmployeeSkill> EmployeeSkills => Set<EmployeeSkill>();
    public DbSet<WorkingHour> WorkingHours => Set<WorkingHour>();
    public DbSet<BusySlot> BusySlots => Set<BusySlot>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<AppointmentLine> AppointmentLines => Set<AppointmentLine>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<SalonService>(service =>
        {
            service.ToTable("Services");
            service.Property(s => s.Price).HasPrecision(10, 2);
            service.HasIndex(s => s.Name).IsUnique();
        });

        builder.Entity<Employee>(employee =>
        {
            employee.HasIndex(e => e.UserId).IsUnique();
            employee.HasOne(e => e.User)
                .WithOne(u => u.Employee)
                .HasForeignKey<Employee>(e => e.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<EmployeeSkill>(skill =>
        {
            skill.ToTable("EmployeeServices");
            skill.HasKey(s => new { s.EmployeeId, s.ServiceId });
            skill.HasOne(s => s.Employee).WithMany(e => e.Skills).HasForeignKey(s => s.EmployeeId);
            skill.HasOne(s => s.Service).WithMany(s => s.EmployeeSkills).HasForeignKey(s => s.ServiceId);
        });

        builder.Entity<WorkingHour>(hour =>
        {
            hour.HasIndex(h => new { h.EmployeeId, h.Day });
            hour.HasOne(h => h.Employee).WithMany(e => e.WorkingHours).HasForeignKey(h => h.EmployeeId);
        });

        builder.Entity<BusySlot>(slot =>
        {
            slot.HasIndex(s => new { s.EmployeeId, s.StartAt });
            slot.HasOne(s => s.Employee).WithMany(e => e.BusySlots).HasForeignKey(s => s.EmployeeId);
        });

        builder.Entity<Appointment>(appointment =>
        {
            appointment.HasIndex(a => a.Code).IsUnique();
            appointment.HasIndex(a => new { a.EmployeeId, a.StartAt });
            appointment.HasIndex(a => new { a.CustomerId, a.StartAt });
            appointment.Property(a => a.TotalPrice).HasPrecision(10, 2);
            appointment.HasOne(a => a.Customer)
                .WithMany(u => u.Appointments)
                .HasForeignKey(a => a.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            appointment.HasOne(a => a.Employee)
                .WithMany(e => e.Appointments)
                .HasForeignKey(a => a.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AppointmentLine>(line =>
        {
            line.Property(l => l.Price).HasPrecision(10, 2);
            line.HasOne(l => l.Appointment).WithMany(a => a.Lines).HasForeignKey(l => l.AppointmentId);
            line.HasOne(l => l.Service)
                .WithMany()
                .HasForeignKey(l => l.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
