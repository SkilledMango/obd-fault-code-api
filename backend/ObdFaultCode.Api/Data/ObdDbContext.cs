using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using ObdFaultCode.Api.Models;

namespace ObdFaultCode.Api.Data;

/// <summary>
/// EF Core context for the fault-code catalogue (SQLite). The schema is
/// created with EnsureCreated rather than migrations: the catalogue is
/// reference data rebuilt from the seed file on every start, so there is
/// no user data to migrate. If writable data ever lands here, that is the
/// point to introduce migrations.
/// </summary>
public sealed class ObdDbContext(DbContextOptions<ObdDbContext> options)
    : DbContext(options)
{
    public DbSet<FaultCodeEntity> FaultCodes => Set<FaultCodeEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var causesConverter = new ValueConverter<List<string>, string>(
            causes => JsonSerializer.Serialize(causes, (JsonSerializerOptions?)null),
            json => JsonSerializer.Deserialize<List<string>>(json, (JsonSerializerOptions?)null)
                    ?? new List<string>());

        var causesComparer = new ValueComparer<List<string>>(
            (a, b) => (a ?? new List<string>()).SequenceEqual(b ?? new List<string>()),
            causes => causes.Aggregate(0, (hash, cause) => HashCode.Combine(hash, cause)),
            causes => causes.ToList());

        modelBuilder.Entity<FaultCodeEntity>(entity =>
        {
            entity.HasKey(e => e.Code);
            entity.Property(e => e.Code).HasMaxLength(5);
            entity.Property(e => e.System).IsRequired().HasMaxLength(32);
            entity.Property(e => e.Title).IsRequired();
            entity.Property(e => e.TitleHe).IsRequired();
            entity.Property(e => e.PlainExplanation).IsRequired();
            entity.Property(e => e.PlainExplanationHe).IsRequired();
            // Severity as readable text in the database, not a bare integer,
            // so the SQLite file stays inspectable by hand.
            entity.Property(e => e.Severity)
                .HasConversion(new EnumToStringConverter<Severity>())
                .HasMaxLength(16);
            entity.Property(e => e.CommonCauses)
                .HasConversion(causesConverter, causesComparer)
                .IsRequired();
            entity.Property(e => e.CommonCausesHe)
                .HasConversion(causesConverter, causesComparer)
                .IsRequired();
            entity.Property(e => e.DriveAdvice).IsRequired();
            entity.Property(e => e.DriveAdviceHe).IsRequired();
            entity.Property(e => e.Source).IsRequired();

            entity.HasIndex(e => e.System);
            entity.HasIndex(e => e.Severity);
        });
    }
}
