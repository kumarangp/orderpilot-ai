using Microsoft.EntityFrameworkCore;

namespace OrderPilot.Api.Data.App;

// EF Core DbContext for the app's OWN database (OrderPilot), using the orderpilot_app login,
// which may read and write. WideWorldImporters stays behind the separate read-only WwiDbContext.
// Two contexts = two security boundaries: the AI's data tools can never reach this write path.
public sealed class OrderPilotDbContext(DbContextOptions<OrderPilotDbContext> options) : DbContext(options)
{
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();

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

        // Orders entered in OrderPilot (manual screen or confirmed AI drafts): app.SalesOrders + lines.
        b.Entity<SalesOrder>(e =>
        {
            e.ToTable("SalesOrders", "app").HasKey(x => x.Id);
            e.HasIndex(x => x.IdempotencyKey).IsUnique();    // the database itself blocks duplicates
            e.Property(x => x.CustomerPO).HasMaxLength(50);
            e.Property(x => x.Source).HasMaxLength(20).IsUnicode(false);
            e.HasMany(x => x.Lines).WithOne().HasForeignKey(x => x.SalesOrderId);
            e.Property(x => x.RowVersion).IsRowVersion();        // Day 8: optimistic concurrency token
        });
        b.Entity<SalesOrderLine>(e =>
        {
            e.ToTable("SalesOrderLines", "app").HasKey(x => x.Id);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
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

public sealed class SalesOrder
{
    public int Id { get; set; }                       // identity, starts at 73650
    public Guid IdempotencyKey { get; set; }
    public int CustomerId { get; set; }               // WideWorldImporters Sales.Customers
    public string? CustomerPO { get; set; }
    public DateOnly? RequiredDate { get; set; }
    public string Source { get; set; } = "Manual";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public int? EntrySeconds { get; set; }            // Day 6: effort to enter the order (Manual vs AI report)
    public int? EntryClicks { get; set; }
    public DateTime? ModifiedAtUtc { get; set; }      // Day 8: last change (null = never changed)
    public byte[] RowVersion { get; set; } = [];      // Day 8: SQL rowversion, changes on every UPDATE
    public List<SalesOrderLine> Lines { get; set; } = [];
}

public sealed class SalesOrderLine
{
    public int Id { get; set; }
    public int SalesOrderId { get; set; }
    public int StockItemId { get; set; }              // WideWorldImporters Warehouse.StockItems
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}
