using Microsoft.EntityFrameworkCore;

namespace OrderPilot.Api.Data.Master;

// EF Core DbContext for WRITING master data (customers, stock items) in WideWorldImporters.
// - Separate from the read-only WwiDbContext that the AI tools use, so the AI path still cannot write.
// - Connects as orderpilot_app, which is granted write access to these four tables ONLY
//   (database/04_day6_master_data.sql). Any other write fails at the database, whatever the code does.
// - IDs come from WideWorldImporters' own SEQUENCES (NEXT VALUE FOR), like the rest of that database.
public sealed class WwiMasterDbContext(DbContextOptions<WwiMasterDbContext> options) : DbContext(options)
{
    public DbSet<MasterCustomer> Customers => Set<MasterCustomer>();
    public DbSet<MasterPerson> People => Set<MasterPerson>();
    public DbSet<MasterStockItem> StockItems => Set<MasterStockItem>();
    public DbSet<MasterStockItemHolding> StockItemHoldings => Set<MasterStockItemHolding>();

    // Read-only lookups for the dropdowns
    public DbSet<CustomerCategory> CustomerCategories => Set<CustomerCategory>();
    public DbSet<DeliveryMethod> DeliveryMethods => Set<DeliveryMethod>();
    public DbSet<MasterCity> Cities => Set<MasterCity>();
    public DbSet<StateProvince> StateProvinces => Set<StateProvince>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<Color> Colors => Set<Color>();
    public DbSet<PackageType> PackageTypes => Set<PackageType>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // The tables are system-versioned (temporal). ValidFrom/ValidTo are not mapped,
        // so EF never writes them and SQL Server fills them in.
        b.Entity<MasterCustomer>(e =>
        {
            e.ToTable("Customers", "Sales").HasKey(x => x.CustomerID);
            e.Property(x => x.CustomerID).ValueGeneratedNever();      // we take it from the sequence
            e.Property(x => x.CreditLimit).HasPrecision(18, 2);
            e.Property(x => x.StandardDiscountPercentage).HasPrecision(18, 3);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CustomerCategoryID);
            e.HasOne(x => x.PrimaryContact).WithMany().HasForeignKey(x => x.PrimaryContactPersonID);
            e.HasOne(x => x.DeliveryCity).WithMany().HasForeignKey(x => x.DeliveryCityID);
            // BillToCustomerID is deliberately NOT mapped as a relationship: a head office bills to
            // ITSELF, and EF Core reports a self-reference on the same new row as a circular dependency.
        });

        b.Entity<MasterPerson>(e =>
        {
            e.ToTable("People", "Application").HasKey(x => x.PersonID);
            e.Property(x => x.PersonID).ValueGeneratedNever();
        });

        b.Entity<MasterStockItem>(e =>
        {
            e.ToTable("StockItems", "Warehouse").HasKey(x => x.StockItemID);
            e.Property(x => x.StockItemID).ValueGeneratedNever();
            e.Property(x => x.UnitPrice).HasPrecision(18, 2);
            e.Property(x => x.RecommendedRetailPrice).HasPrecision(18, 2);
            e.Property(x => x.TaxRate).HasPrecision(18, 3);
            e.Property(x => x.TypicalWeightPerUnit).HasPrecision(18, 3);
            e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierID);
            e.HasOne(x => x.UnitPackage).WithMany().HasForeignKey(x => x.UnitPackageID);
            e.HasOne(x => x.Holding).WithOne().HasForeignKey<MasterStockItemHolding>(x => x.StockItemID);
        });

        b.Entity<MasterStockItemHolding>(e =>
        {
            e.ToTable("StockItemHoldings", "Warehouse").HasKey(x => x.StockItemID);
            e.Property(x => x.StockItemID).ValueGeneratedNever();
            e.Property(x => x.LastCostPrice).HasPrecision(18, 2);
        });

        b.Entity<CustomerCategory>(e => e.ToTable("CustomerCategories", "Sales").HasKey(x => x.CustomerCategoryID));
        b.Entity<DeliveryMethod>(e => e.ToTable("DeliveryMethods", "Application").HasKey(x => x.DeliveryMethodID));
        b.Entity<MasterCity>(e =>
        {
            e.ToTable("Cities", "Application").HasKey(x => x.CityID);
            e.HasOne(x => x.StateProvince).WithMany().HasForeignKey(x => x.StateProvinceID);
        });
        b.Entity<StateProvince>(e => e.ToTable("StateProvinces", "Application").HasKey(x => x.StateProvinceID));
        b.Entity<Supplier>(e => e.ToTable("Suppliers", "Purchasing").HasKey(x => x.SupplierID));
        b.Entity<Color>(e => e.ToTable("Colors", "Warehouse").HasKey(x => x.ColorID));
        b.Entity<PackageType>(e => e.ToTable("PackageTypes", "Warehouse").HasKey(x => x.PackageTypeID));
    }

    /// <summary>Next ID from a WideWorldImporters sequence, e.g. "Sequences.CustomerID".</summary>
    public async Task<int> NextIdAsync(string sequence, CancellationToken ct)
    {
        // NEXT VALUE FOR can't sit inside the sub-query EF would wrap around SqlQuery, so use plain ADO.NET.
        // The sequence name is one of three constants in MasterDataService, never user input.
        var conn = Database.GetDbConnection();
        await Database.OpenConnectionAsync(ct);
        try
        {
            await using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT NEXT VALUE FOR {sequence}";
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }
        finally
        {
            await Database.CloseConnectionAsync();
        }
    }
}

// ---------- Entities: property names = column names ----------

public sealed class MasterCustomer
{
    public int CustomerID { get; set; }
    public string CustomerName { get; set; } = "";
    public int BillToCustomerID { get; set; }               // = CustomerID for a head office
    public int CustomerCategoryID { get; set; }
    public int PrimaryContactPersonID { get; set; }
    public int DeliveryMethodID { get; set; }
    public int DeliveryCityID { get; set; }
    public int PostalCityID { get; set; }
    public decimal? CreditLimit { get; set; }
    public DateOnly AccountOpenedDate { get; set; }
    public decimal StandardDiscountPercentage { get; set; }
    public bool IsStatementSent { get; set; }
    public bool IsOnCreditHold { get; set; }
    public int PaymentDays { get; set; }
    public string PhoneNumber { get; set; } = "";
    public string FaxNumber { get; set; } = "";
    public string WebsiteURL { get; set; } = "";
    public string DeliveryAddressLine1 { get; set; } = "";
    public string? DeliveryAddressLine2 { get; set; }
    public string DeliveryPostalCode { get; set; } = "";
    public string PostalAddressLine1 { get; set; } = "";
    public string? PostalAddressLine2 { get; set; }
    public string PostalPostalCode { get; set; } = "";
    public int LastEditedBy { get; set; }

    public CustomerCategory Category { get; set; } = null!;
    public MasterPerson PrimaryContact { get; set; } = null!;
    public MasterCity DeliveryCity { get; set; } = null!;
}

public sealed class MasterPerson
{
    public int PersonID { get; set; }
    public string FullName { get; set; } = "";
    public string PreferredName { get; set; } = "";
    public bool IsPermittedToLogon { get; set; }
    public string? LogonName { get; set; }
    public bool IsExternalLogonProvider { get; set; }
    public bool IsSystemUser { get; set; }
    public bool IsEmployee { get; set; }
    public bool IsSalesperson { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FaxNumber { get; set; }
    public string? EmailAddress { get; set; }
    public int LastEditedBy { get; set; }
}

public sealed class MasterStockItem
{
    public int StockItemID { get; set; }
    public string StockItemName { get; set; } = "";
    public int SupplierID { get; set; }
    public int? ColorID { get; set; }
    public int UnitPackageID { get; set; }
    public int OuterPackageID { get; set; }
    public string? Brand { get; set; }
    public string? Size { get; set; }
    public int LeadTimeDays { get; set; }
    public int QuantityPerOuter { get; set; }
    public bool IsChillerStock { get; set; }
    public string? Barcode { get; set; }
    public decimal TaxRate { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal? RecommendedRetailPrice { get; set; }
    public decimal TypicalWeightPerUnit { get; set; }
    public int LastEditedBy { get; set; }

    public Supplier Supplier { get; set; } = null!;
    public PackageType UnitPackage { get; set; } = null!;
    public MasterStockItemHolding? Holding { get; set; }
}

public sealed class MasterStockItemHolding
{
    public int StockItemID { get; set; }
    public int QuantityOnHand { get; set; }
    public string BinLocation { get; set; } = "";
    public int LastStocktakeQuantity { get; set; }
    public decimal LastCostPrice { get; set; }
    public int ReorderLevel { get; set; }
    public int TargetStockLevel { get; set; }
    public int LastEditedBy { get; set; }
    public DateTime LastEditedWhen { get; set; }
}

public sealed class CustomerCategory
{
    public int CustomerCategoryID { get; set; }
    public string CustomerCategoryName { get; set; } = "";
}

public sealed class DeliveryMethod
{
    public int DeliveryMethodID { get; set; }
    public string DeliveryMethodName { get; set; } = "";
}

public sealed class MasterCity
{
    public int CityID { get; set; }
    public string CityName { get; set; } = "";
    public int StateProvinceID { get; set; }
    public StateProvince StateProvince { get; set; } = null!;
}

public sealed class StateProvince
{
    public int StateProvinceID { get; set; }
    public string StateProvinceCode { get; set; } = "";
}

public sealed class Supplier
{
    public int SupplierID { get; set; }
    public string SupplierName { get; set; } = "";
}

public sealed class Color
{
    public int ColorID { get; set; }
    public string ColorName { get; set; } = "";
}

public sealed class PackageType
{
    public int PackageTypeID { get; set; }
    public string PackageTypeName { get; set; } = "";
}
