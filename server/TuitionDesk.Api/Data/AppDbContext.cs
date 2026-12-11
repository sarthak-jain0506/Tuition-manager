using Microsoft.EntityFrameworkCore;
using TuitionDesk.Api.Models;

namespace TuitionDesk.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Batch> Batches => Set<Batch>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<FeeRecord> FeeRecords => Set<FeeRecord>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Attendance> Attendance => Set<Attendance>();
    public DbSet<ReminderMessage> ReminderMessages => Set<ReminderMessage>();
    public DbSet<PausePhrase> PausePhrases => Set<PausePhrase>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>().HasIndex(x => x.Phone).IsUnique();

        b.Entity<Student>().Property(x => x.MonthlyFee).HasPrecision(10, 2);
        b.Entity<Student>().Property(x => x.Version).IsConcurrencyToken();
        b.Entity<Student>().HasIndex(x => x.ParentPhone);

        b.Entity<Batch>().Property(x => x.Version).IsConcurrencyToken();

        b.Entity<FeeRecord>().Property(x => x.Amount).HasPrecision(10, 2);
        b.Entity<FeeRecord>().Property(x => x.PaidAmount).HasPrecision(10, 2);
        b.Entity<FeeRecord>().Property(x => x.Version).IsConcurrencyToken();
        b.Entity<FeeRecord>().HasIndex(x => new { x.StudentId, x.Year, x.Month }).IsUnique();

        b.Entity<Payment>().Property(x => x.Amount).HasPrecision(10, 2);
        b.Entity<Payment>().HasIndex(x => x.ClientId).IsUnique();

        b.Entity<Attendance>().HasIndex(x => new { x.StudentId, x.Date }).IsUnique();

        b.Entity<AppSetting>().HasKey(x => x.Key);
    }
}
