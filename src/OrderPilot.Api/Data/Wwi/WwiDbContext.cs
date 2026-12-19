using Microsoft.EntityFrameworkCore;

namespace OrderPilot.Api.Data.Wwi;

// EF Core DbContext for WideWorldImporters - READ ONLY.
// - Registered with AddDbContext => SCOPED (one context per HTTP request, never shared across threads).
// - Uses the orderpilot_reader login, and SaveChanges is blocked below, so writes are impossible twice over.
// - No migrations: the database already exists, we only map to it ("database-first" style, by hand).
public sealed class WwiDbContext(DbContextOptions<WwiDbContext> options) : DbContext(options)
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<City> Cities => Set<City>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderLine> OrderLines => Set<OrderLine>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<StockItem> StockItems => Set<StockItem>();
    public DbSet<StockItemHolding> StockItemHoldings => Set<StockItemHolding>();
    public DbSet<CustomerTransaction> CustomerTransactions => Set<CustomerTransaction>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Fluent API: table/schema names, keys, relationships and decimal precision.
        // Only this method knows the physical database layout.
        b.Entity<Customer>(e =>
        {
            e.ToTable("Customers", "Sales").HasKey(x => x.CustomerID);
            e.Property(x => x.CreditLimit).HasPrecision(18, 2);
            e.HasOne(x => x.DeliveryCity).WithMany().HasForeignKey(x => x.DeliveryCityID);
        });

        b.Entity<City>(e => e.ToTable("Cities", "Application").HasKey(x => x.CityID));

        b.Entity<Order>(e =>
        {
            e.ToTable("Orders", "Sales").HasKey(x => x.OrderID);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerID);
            e.HasMany(x => x.Lines).WithOne(x => x.Order).HasForeignKey(x => x.OrderID);
        });

        b.Entity<OrderLine>(e =>
        {
            e.ToTable("OrderLines", "Sales").HasKey(x => x.OrderLineID);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
        });

        b.Entity<Invoice>(e =>
        {
            e.ToTable("Invoices", "Sales").HasKey(x => x.InvoiceID);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerID);
            e.HasMany(x => x.Lines).WithOne(x => x.Invoice).HasForeignKey(x => x.InvoiceID);
        });

        b.Entity<InvoiceLine>(e =>
        {
            e.ToTable("InvoiceLines", "Sales").HasKey(x => x.InvoiceLineID);
            e.Property(x => x.ExtendedPrice).HasPrecision(18, 2);
        });

        b.Entity<StockItem>(e =>
        {
            e.ToTable("StockItems", "Warehouse").HasKey(x => x.StockItemID);
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierID);
        });

        b.Entity<Supplier>(e => e.ToTable("Suppliers", "Purchasing").HasKey(x => x.SupplierID));

        b.Entity<CustomerTransaction>(e =>
        {
            e.ToTable("CustomerTransactions", "Sales").HasKey(x => x.CustomerTransactionID);
            e.Property(x => x.OutstandingBalance).HasPrecision(18, 2);
        });

        b.Entity<StockItemHolding>(e =>
        {
            e.ToTable("StockItemHoldings", "Warehouse").HasKey(x => x.StockItemID);
            e.HasOne(x => x.StockItem).WithOne(x => x.Holding).HasForeignKey<StockItemHolding>(x => x.StockItemID);
        });
    }

    // Safety net: this context is for reading only.
    public override int SaveChanges(bool acceptAllChangesOnSuccess) =>
        throw new InvalidOperationException("WwiDbContext is read-only.");

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken ct = default) =>
        throw new InvalidOperationException("WwiDbContext is read-only.");
}
