using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using GreaseMonkeyJournal.Api.Components.Models;

namespace GreaseMonkeyJournal.Api.Components.DbContext;

public class VehicleLogDbContext : IdentityDbContext<IdentityUser>
{
    public VehicleLogDbContext(DbContextOptions<VehicleLogDbContext> options) : base(options) { }
    public DbSet<Vehicle> Vehicles { get; set; } = default!;
    public DbSet<LogEntry> LogEntries { get; set; } = default!;
    public DbSet<Reminder> Reminders { get; set; } = default!;
    public DbSet<NotificationSettings> NotificationSettings { get; set; } = default!;
    public DbSet<VehicleInfoCard> VehicleInfoCards { get; set; } = default!;
    public DbSet<LogAttachment> LogAttachments { get; set; } = default!;
    public DbSet<VehiclePart> VehicleParts { get; set; } = default!;
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Vehicle>().HasKey(v => v.Id);
        modelBuilder.Entity<LogEntry>().HasKey(l => l.Id);
        modelBuilder.Entity<LogEntry>()
            .HasOne(l => l.Vehicle)
            .WithMany()
            .HasForeignKey(l => l.VehicleId);
        modelBuilder.Entity<LogEntry>()
            .HasIndex(l => l.VehicleId);
        // Reminder relationship
        modelBuilder.Entity<Reminder>().HasKey(r => r.Id);
        modelBuilder.Entity<Reminder>()
            .HasOne(r => r.Vehicle)
            .WithMany(v => v.Reminders)
            .HasForeignKey(r => r.VehicleId);
        modelBuilder.Entity<Reminder>()
            .HasIndex(r => r.VehicleId);
        
        // NotificationSettings configuration
        modelBuilder.Entity<NotificationSettings>().HasKey(n => n.Id);
        modelBuilder.Entity<NotificationSettings>()
            .HasIndex(n => n.UserEmail)
            .IsUnique();

        // VehicleInfoCard relationship
        modelBuilder.Entity<VehicleInfoCard>().HasKey(c => c.Id);
        modelBuilder.Entity<VehicleInfoCard>()
            .HasOne(c => c.Vehicle)
            .WithMany(v => v.InfoCards)
            .HasForeignKey(c => c.VehicleId);
        modelBuilder.Entity<VehicleInfoCard>()
            .HasIndex(c => c.VehicleId);

        // VehiclePart relationship
        modelBuilder.Entity<VehiclePart>().HasKey(p => p.Id);
        modelBuilder.Entity<VehiclePart>()
            .HasOne(p => p.Vehicle)
            .WithMany(v => v.Parts)
            .HasForeignKey(p => p.VehicleId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<VehiclePart>()
            .HasIndex(p => p.VehicleId);
        modelBuilder.Entity<VehiclePart>()
            .Property(p => p.LastPrice)
            .HasPrecision(18, 2);
        modelBuilder.Entity<VehiclePart>()
            .Property(p => p.QuantityPerService)
            .HasPrecision(18, 3);

        // LogAttachment relationship
        modelBuilder.Entity<LogAttachment>().HasKey(a => a.Id);
        modelBuilder.Entity<LogAttachment>()
            .HasOne(a => a.LogEntry)
            .WithMany(l => l.Attachments)
            .HasForeignKey(a => a.LogEntryId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<LogAttachment>()
            .HasIndex(a => a.LogEntryId);
    }
}
