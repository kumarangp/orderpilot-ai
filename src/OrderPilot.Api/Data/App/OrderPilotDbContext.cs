using Microsoft.EntityFrameworkCore;

namespace OrderPilot.Api.Data.App;

// EF Core DbContext for the app's OWN database (OrderPilot), using the orderpilot_app login,
// which may read and write. WideWorldImporters stays behind the separate read-only WwiDbContext.
// Two contexts = two security boundaries: the AI's data tools can never reach this write path.
public sealed class OrderPilotDbContext(DbContextOptions<OrderPilotDbContext> options) : DbContext(options)
{
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<AuditLogEntry>(e =>
        {
            e.ToTable("AuditLog", "ai").HasKey(x => x.Id);
            e.Property(x => x.Question).HasMaxLength(2000);
            e.Property(x => x.ToolsUsed).HasMaxLength(1000);
            e.Property(x => x.Provider).HasMaxLength(50);
            e.Property(x => x.Model).HasMaxLength(100);
            e.Property(x => x.ErrorMessage).HasMaxLength(2000);
        });
    }
}

// Maps to ai.AuditLog (created by database/02_create_orderpilot_db.sql).
public sealed class AuditLogEntry
{
    public long Id { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public string Question { get; set; } = "";
    public string? ToolsUsed { get; set; }
    public string Provider { get; set; } = "";
    public string Model { get; set; } = "";
    public int? InputTokens { get; set; }
    public int? OutputTokens { get; set; }
    public int DurationMs { get; set; }
    public bool Succeeded { get; set; }
    public string? ErrorMessage { get; set; }
}
