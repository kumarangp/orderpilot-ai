using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using OrderPilot.Api.Data.App;
using OrderPilot.Api.Data.Master;
using OrderPilot.Api.Infrastructure;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Errors;
using OrderPilot.Core.MasterData;
using OrderPilot.Core.Models;

namespace OrderPilot.Api.Services;

// SCOPED. CRUD for customers and stock items in WideWorldImporters.
// Flow for every save: field rules (pure validator) -> database rules (unique name, IDs exist)
// -> write in ONE SaveChanges (one transaction) -> invalidate cached customer searches.
public sealed class MasterDataService(
    WwiMasterDbContext db,
    OrderPilotDbContext app,
    CustomerCacheSignal customerCache,
    ILogger<MasterDataService> logger) : IMasterDataService
{
    public const int PageSize = 25;
    private const int SystemPersonId = 1;    // WideWorldImporters' "Data Conversion Only" person, used as LastEditedBy

    // ======================= Lookups =======================

    public async Task<MasterLookups> GetLookupsAsync(CancellationToken ct)
    {
        // One DbContext can't run queries in parallel, so these run one after another (all small).
        var categories = await db.CustomerCategories.AsNoTracking().OrderBy(x => x.CustomerCategoryName)
            .Select(x => new LookupItem(x.CustomerCategoryID, x.CustomerCategoryName)).ToListAsync(ct);
        var methods = await db.DeliveryMethods.AsNoTracking().OrderBy(x => x.DeliveryMethodName)
            .Select(x => new LookupItem(x.DeliveryMethodID, x.DeliveryMethodName)).ToListAsync(ct);
        var headOffices = await db.Customers.AsNoTracking().Where(c => c.BillToCustomerID == c.CustomerID)
            .OrderBy(c => c.CustomerName).Select(c => new LookupItem(c.CustomerID, c.CustomerName)).ToListAsync(ct);
        var suppliers = await db.Suppliers.AsNoTracking().OrderBy(x => x.SupplierName)
            .Select(x => new LookupItem(x.SupplierID, x.SupplierName)).ToListAsync(ct);
        var colors = await db.Colors.AsNoTracking().OrderBy(x => x.ColorName)
            .Select(x => new LookupItem(x.ColorID, x.ColorName)).ToListAsync(ct);
        var packages = await db.PackageTypes.AsNoTracking().OrderBy(x => x.PackageTypeName)
            .Select(x => new LookupItem(x.PackageTypeID, x.PackageTypeName)).ToListAsync(ct);
        return new MasterLookups(categories, methods, headOffices, suppliers, colors, packages);
    }

    public async Task<IReadOnlyList<CityLookup>> SearchCitiesAsync(string name, CancellationToken ct)
    {
        var term = (name ?? "").Trim();
        if (term.Length is < 2 or > 50) throw new ArgumentException("City search text must be 2 to 50 characters.");
        return await db.Cities.AsNoTracking()
            .Where(c => c.CityName.StartsWith(term))
            .OrderBy(c => c.CityName).ThenBy(c => c.StateProvince.StateProvinceCode)
            .Take(20)
            .Select(c => new CityLookup(c.CityID, c.CityName + ", " + c.StateProvince.StateProvinceCode))
            .ToListAsync(ct);
    }

    // ======================= Customers =======================

    public async Task<PagedResult<CustomerListRow>> ListCustomersAsync(string? search, int? categoryId, int page, CancellationToken ct)
    {
        CheckPaging(search, page);
        var query = db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = int.TryParse(term, out var id)
                ? query.Where(c => c.CustomerID == id || c.CustomerName.Contains(term))
                : query.Where(c => c.CustomerName.Contains(term));
        }
        if (categoryId is > 0) query = query.Where(c => c.CustomerCategoryID == categoryId);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(c => c.CustomerName)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new CustomerListRow(
                c.CustomerID,
                c.CustomerName,
                c.Category.CustomerCategoryName,
                c.DeliveryCity.CityName + ", " + c.DeliveryCity.StateProvince.StateProvinceCode,
                c.CreditLimit,
                c.BillToCustomerID == c.CustomerID
                    ? "Head office"
                    : db.Customers.Where(h => h.CustomerID == c.BillToCustomerID).Select(h => h.CustomerName).FirstOrDefault() ?? "",
                c.IsOnCreditHold))
            .ToListAsync(ct);
        return new PagedResult<CustomerListRow>(rows, total, page, PageSize);
    }

    public async Task<CustomerDetails?> GetCustomerAsync(int customerId, CancellationToken ct) =>
        await db.Customers.AsNoTracking()
            .Where(c => c.CustomerID == customerId)
            .Select(c => new CustomerDetails(
                c.CustomerID,
                c.CustomerName,
                c.CustomerCategoryID,
                c.BillToCustomerID == c.CustomerID ? (int?)null : c.BillToCustomerID,
                c.PrimaryContact.FullName,
                c.PhoneNumber,
                c.PrimaryContact.EmailAddress,
                c.DeliveryMethodID,
                c.DeliveryCityID,
                c.DeliveryCity.CityName + ", " + c.DeliveryCity.StateProvince.StateProvinceCode,
                c.DeliveryAddressLine1,
                c.DeliveryAddressLine2,
                c.DeliveryPostalCode,
                c.CreditLimit,
                c.PaymentDays,
                c.IsOnCreditHold,
                c.WebsiteURL))
            .FirstOrDefaultAsync(ct);

    public async Task<int> CreateCustomerAsync(CustomerUpsert request, CancellationToken ct)
    {
        await ValidateCustomerAsync(null, request, ct);

        // IDs from WideWorldImporters' sequences, so a head office can bill to its own new ID.
        var personId = await db.NextIdAsync("Sequences.PersonID", ct);
        var customerId = await db.NextIdAsync("Sequences.CustomerID", ct);

        var contact = new MasterPerson { PersonID = personId, LogonName = "NO LOGON", LastEditedBy = SystemPersonId };
        ApplyContact(contact, request);

        var customer = new MasterCustomer
        {
            CustomerID = customerId,
            PrimaryContactPersonID = personId,
            AccountOpenedDate = DateOnly.FromDateTime(DateTime.Today),
            StandardDiscountPercentage = 0,
            IsStatementSent = false,
            LastEditedBy = SystemPersonId,
        };
        ApplyCustomer(customer, request);

        db.People.Add(contact);
        db.Customers.Add(customer);
        await SaveAsync("customerName", "A customer with this name already exists.", ct);   // person + customer: one transaction

        customerCache.Invalidate();
        logger.LogInformation("Customer {CustomerId} created: {Name}", customerId, customer.CustomerName);
        return customerId;
    }

    public async Task<bool> UpdateCustomerAsync(int customerId, CustomerUpsert request, CancellationToken ct)
    {
        var customer = await db.Customers.Include(c => c.PrimaryContact).FirstOrDefaultAsync(c => c.CustomerID == customerId, ct);
        if (customer is null) return false;

        await ValidateCustomerAsync(customerId, request, ct);
        ApplyCustomer(customer, request);
        ApplyContact(customer.PrimaryContact, request);
        customer.LastEditedBy = SystemPersonId;

        await SaveAsync("customerName", "A customer with this name already exists.", ct);
        customerCache.Invalidate();
        logger.LogInformation("Customer {CustomerId} updated", customerId);
        return true;
    }

    public async Task<DeleteCheck?> CheckCustomerDeleteAsync(int customerId, CancellationToken ct)
    {
        var name = await db.Customers.AsNoTracking().Where(c => c.CustomerID == customerId)
            .Select(c => c.CustomerName).FirstOrDefaultAsync(ct);
        if (name is null) return null;

        // Parameterised raw SQL: {customerId} becomes a SQL parameter, never pasted into the text.
        var history = (await db.Database.SqlQuery<int>($"""
            SELECT (SELECT COUNT(*) FROM Sales.Orders               WHERE CustomerID = {customerId})
                 + (SELECT COUNT(*) FROM Sales.Invoices             WHERE CustomerID = {customerId})
                 + (SELECT COUNT(*) FROM Sales.CustomerTransactions WHERE CustomerID = {customerId})
                 + (SELECT COUNT(*) FROM Sales.SpecialDeals         WHERE CustomerID = {customerId}) AS [Value]
            """).ToListAsync(ct)).Single();
        var appOrders = await app.SalesOrders.CountAsync(o => o.CustomerId == customerId, ct);
        var branches = await db.Customers.CountAsync(c => c.BillToCustomerID == customerId && c.CustomerID != customerId, ct);

        if (appOrders + history > 0)
            return new DeleteCheck(false,
                $"{name} has {appOrders + history:N0} orders, invoices or payments, so it cannot be deleted. Put the account on credit hold instead.");
        if (branches > 0)
            return new DeleteCheck(false, $"{name} is the head office for {branches} branch account(s). Change or delete those first.");
        return new DeleteCheck(true, null);
    }

    public async Task<bool> DeleteCustomerAsync(int customerId, CancellationToken ct)
    {
        var check = await CheckCustomerDeleteAsync(customerId, ct);
        if (check is null) return false;
        if (!check.CanDelete) throw new ConflictException(check.Reason!);

        var customer = await db.Customers.FirstAsync(c => c.CustomerID == customerId, ct);
        db.Customers.Remove(customer);   // the contact person stays: People rows may be used elsewhere
        await DeleteAsync(ct);
        customerCache.Invalidate();
        logger.LogInformation("Customer {CustomerId} deleted", customerId);
        return true;
    }

    private async Task ValidateCustomerAsync(int? customerId, CustomerUpsert r, CancellationToken ct)
    {
        var errors = MasterDataValidator.Validate(r);
        var name = (r.CustomerName ?? "").Trim();

        if (!errors.ContainsKey("customerName")
            && await db.Customers.AnyAsync(c => c.CustomerName == name && c.CustomerID != customerId, ct))
            errors["customerName"] = "A customer with this name already exists.";
        if (r.CustomerCategoryId > 0 && !await db.CustomerCategories.AnyAsync(x => x.CustomerCategoryID == r.CustomerCategoryId, ct))
            errors["customerCategoryId"] = "Unknown category.";
        if (r.DeliveryMethodId > 0 && !await db.DeliveryMethods.AnyAsync(x => x.DeliveryMethodID == r.DeliveryMethodId, ct))
            errors["deliveryMethodId"] = "Unknown delivery method.";
        if (r.DeliveryCityId > 0 && !await db.Cities.AnyAsync(x => x.CityID == r.DeliveryCityId, ct))
            errors["deliveryCityId"] = "Unknown city.";

        var billTo = r.BillToCustomerId is { } b && b != customerId ? b : (int?)null;
        if (billTo is not null
            && !await db.Customers.AnyAsync(c => c.CustomerID == billTo && c.BillToCustomerID == c.CustomerID, ct))
            errors["billToCustomerId"] = "Choose a head office (a customer that bills to itself).";
        if (billTo is not null && customerId is not null
            && await db.Customers.AnyAsync(c => c.BillToCustomerID == customerId && c.CustomerID != customerId, ct))
            errors["billToCustomerId"] = "This customer is a head office for other accounts, so it must keep billing to itself.";

        if (errors.Count > 0) throw new ValidationFailedException(errors);
    }

    private static void ApplyCustomer(MasterCustomer c, CustomerUpsert r)
    {
        c.CustomerName = r.CustomerName.Trim();
        c.CustomerCategoryID = r.CustomerCategoryId;
        c.BillToCustomerID = r.BillToCustomerId is { } b && b != c.CustomerID ? b : c.CustomerID;   // none = head office
        c.DeliveryMethodID = r.DeliveryMethodId;
        c.DeliveryCityID = r.DeliveryCityId;
        c.PostalCityID = r.DeliveryCityId;                       // one address used for both
        c.CreditLimit = r.CreditLimit;
        c.PaymentDays = r.PaymentDays;
        c.IsOnCreditHold = r.IsOnCreditHold;
        c.PhoneNumber = r.PhoneNumber.Trim();
        c.FaxNumber = r.PhoneNumber.Trim();                      // required column; the form has no fax
        c.WebsiteURL = r.WebsiteUrl?.Trim() ?? "";
        c.DeliveryAddressLine1 = r.AddressLine1.Trim();
        c.DeliveryAddressLine2 = Clean(r.AddressLine2);
        c.DeliveryPostalCode = r.PostalCode.Trim();
        c.PostalAddressLine1 = c.DeliveryAddressLine1;
        c.PostalAddressLine2 = c.DeliveryAddressLine2;
        c.PostalPostalCode = c.DeliveryPostalCode;
    }

    private static void ApplyContact(MasterPerson p, CustomerUpsert r)
    {
        p.FullName = r.ContactName.Trim();
        p.PreferredName = p.FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
        p.PhoneNumber = r.PhoneNumber.Trim();
        p.FaxNumber = r.PhoneNumber.Trim();
        p.EmailAddress = Clean(r.EmailAddress);
        p.LastEditedBy = SystemPersonId;
    }

    // ======================= Stock items =======================

    public async Task<PagedResult<StockItemListRow>> ListStockItemsAsync(string? search, int? supplierId, int page, CancellationToken ct)
    {
        CheckPaging(search, page);
        var query = db.StockItems.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = int.TryParse(term, out var id)
                ? query.Where(s => s.StockItemID == id || s.StockItemName.Contains(term))
                : query.Where(s => s.StockItemName.Contains(term));
        }
        if (supplierId is > 0) query = query.Where(s => s.SupplierID == supplierId);

        var total = await query.CountAsync(ct);
        var rows = await query
            .OrderBy(s => s.StockItemName)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(s => new StockItemListRow(
                s.StockItemID,
                s.StockItemName,
                s.Supplier.SupplierName,
                s.UnitPackage.PackageTypeName,
                s.UnitPrice,
                s.Holding != null ? s.Holding.QuantityOnHand : 0,
                s.Holding != null ? s.Holding.ReorderLevel : 0))
            .ToListAsync(ct);
        return new PagedResult<StockItemListRow>(rows, total, page, PageSize);
    }

    public async Task<StockItemDetails?> GetStockItemAsync(int stockItemId, CancellationToken ct) =>
        await db.StockItems.AsNoTracking()
            .Where(s => s.StockItemID == stockItemId)
            .Select(s => new StockItemDetails(
                s.StockItemID, s.StockItemName, s.SupplierID, s.ColorID, s.UnitPackageID, s.OuterPackageID,
                s.Brand, s.Size, s.Barcode, s.UnitPrice, s.RecommendedRetailPrice, s.TaxRate, s.TypicalWeightPerUnit,
                s.LeadTimeDays, s.QuantityPerOuter, s.IsChillerStock,
                s.Holding != null ? s.Holding.QuantityOnHand : 0,
                s.Holding != null ? s.Holding.ReorderLevel : 0,
                s.Holding != null ? s.Holding.TargetStockLevel : 0,
                s.Holding != null ? s.Holding.BinLocation : null))
            .FirstOrDefaultAsync(ct);

    public async Task<int> CreateStockItemAsync(StockItemUpsert request, CancellationToken ct)
    {
        await ValidateStockItemAsync(null, request, ct);
        var id = await db.NextIdAsync("Sequences.StockItemID", ct);

        var item = new MasterStockItem { StockItemID = id, LastEditedBy = SystemPersonId };
        ApplyItem(item, request);
        item.Holding = new MasterStockItemHolding
        {
            StockItemID = id,
            LastStocktakeQuantity = request.QuantityOnHand,
            LastCostPrice = 0,              // unknown until the first purchase order is received
        };
        ApplyHolding(item.Holding, request);

        db.StockItems.Add(item);            // item + holding: one transaction
        await SaveAsync("stockItemName", "An item with this name already exists.", ct);
        logger.LogInformation("Stock item {StockItemId} created: {Name}", id, item.StockItemName);
        return id;
    }

    public async Task<bool> UpdateStockItemAsync(int stockItemId, StockItemUpsert request, CancellationToken ct)
    {
        var item = await db.StockItems.Include(s => s.Holding).FirstOrDefaultAsync(s => s.StockItemID == stockItemId, ct);
        if (item is null) return false;

        await ValidateStockItemAsync(stockItemId, request, ct);
        ApplyItem(item, request);
        item.Holding ??= new MasterStockItemHolding
        {
            StockItemID = stockItemId,
            LastStocktakeQuantity = request.QuantityOnHand,
        };
        ApplyHolding(item.Holding, request);

        await SaveAsync("stockItemName", "An item with this name already exists.", ct);
        logger.LogInformation("Stock item {StockItemId} updated", stockItemId);
        return true;
    }

    public async Task<DeleteCheck?> CheckStockItemDeleteAsync(int stockItemId, CancellationToken ct)
    {
        var name = await db.StockItems.AsNoTracking().Where(s => s.StockItemID == stockItemId)
            .Select(s => s.StockItemName).FirstOrDefaultAsync(ct);
        if (name is null) return null;

        var history = (await db.Database.SqlQuery<int>($"""
            SELECT (SELECT COUNT(*) FROM Sales.OrderLines             WHERE StockItemID = {stockItemId})
                 + (SELECT COUNT(*) FROM Sales.InvoiceLines           WHERE StockItemID = {stockItemId})
                 + (SELECT COUNT(*) FROM Purchasing.PurchaseOrderLines WHERE StockItemID = {stockItemId})
                 + (SELECT COUNT(*) FROM Warehouse.StockItemTransactions WHERE StockItemID = {stockItemId})
                 + (SELECT COUNT(*) FROM Sales.SpecialDeals           WHERE StockItemID = {stockItemId}) AS [Value]
            """).ToListAsync(ct)).Single();
        var appLines = await app.SalesOrders.SelectMany(o => o.Lines).CountAsync(l => l.StockItemId == stockItemId, ct);

        return appLines + history > 0
            ? new DeleteCheck(false, $"{name} is used on {appLines + history:N0} order, invoice, purchase or stock lines, " +
                                     "so it cannot be deleted. Set its reorder level to 0 to stop restocking it.")
            : new DeleteCheck(true, null);
    }

    public async Task<bool> DeleteStockItemAsync(int stockItemId, CancellationToken ct)
    {
        var check = await CheckStockItemDeleteAsync(stockItemId, ct);
        if (check is null) return false;
        if (!check.CanDelete) throw new ConflictException(check.Reason!);

        // Raw SQL + EF changes in ONE explicit transaction: all deleted, or nothing.
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlAsync($"DELETE FROM Warehouse.StockItemStockGroups WHERE StockItemID = {stockItemId}", ct);
        var item = await db.StockItems.Include(s => s.Holding).FirstAsync(s => s.StockItemID == stockItemId, ct);
        if (item.Holding is not null) db.StockItemHoldings.Remove(item.Holding);
        db.StockItems.Remove(item);
        await DeleteAsync(ct);
        await tx.CommitAsync(ct);

        logger.LogInformation("Stock item {StockItemId} deleted", stockItemId);
        return true;
    }

    private async Task ValidateStockItemAsync(int? stockItemId, StockItemUpsert r, CancellationToken ct)
    {
        var errors = MasterDataValidator.Validate(r);
        var name = (r.StockItemName ?? "").Trim();

        if (!errors.ContainsKey("stockItemName")
            && await db.StockItems.AnyAsync(s => s.StockItemName == name && s.StockItemID != stockItemId, ct))
            errors["stockItemName"] = "An item with this name already exists.";
        if (r.SupplierId > 0 && !await db.Suppliers.AnyAsync(x => x.SupplierID == r.SupplierId, ct))
            errors["supplierId"] = "Unknown supplier.";
        if (r.ColorId is > 0 && !await db.Colors.AnyAsync(x => x.ColorID == r.ColorId, ct))
            errors["colorId"] = "Unknown color.";
        if (r.UnitPackageId > 0 && !await db.PackageTypes.AnyAsync(x => x.PackageTypeID == r.UnitPackageId, ct))
            errors["unitPackageId"] = "Unknown package type.";
        if (r.OuterPackageId > 0 && !await db.PackageTypes.AnyAsync(x => x.PackageTypeID == r.OuterPackageId, ct))
            errors["outerPackageId"] = "Unknown package type.";

        if (errors.Count > 0) throw new ValidationFailedException(errors);
    }

    private static void ApplyItem(MasterStockItem s, StockItemUpsert r)
    {
        s.StockItemName = r.StockItemName.Trim();
        s.SupplierID = r.SupplierId;
        s.ColorID = r.ColorId is > 0 ? r.ColorId : null;
        s.UnitPackageID = r.UnitPackageId;
        s.OuterPackageID = r.OuterPackageId;
        s.Brand = Clean(r.Brand);
        s.Size = Clean(r.Size);
        s.Barcode = Clean(r.Barcode);
        s.UnitPrice = r.UnitPrice;
        s.RecommendedRetailPrice = r.RecommendedRetailPrice;
        s.TaxRate = r.TaxRate;
        s.TypicalWeightPerUnit = r.TypicalWeightPerUnit;
        s.LeadTimeDays = r.LeadTimeDays;
        s.QuantityPerOuter = r.QuantityPerOuter;
        s.IsChillerStock = r.IsChillerStock;
        s.LastEditedBy = SystemPersonId;
    }

    private static void ApplyHolding(MasterStockItemHolding h, StockItemUpsert r)
    {
        h.QuantityOnHand = r.QuantityOnHand;
        h.ReorderLevel = r.ReorderLevel;
        h.TargetStockLevel = r.TargetStockLevel;
        h.BinLocation = r.BinLocation?.Trim() ?? "";
        h.LastEditedBy = SystemPersonId;
        h.LastEditedWhen = DateTime.Now;
    }

    // ======================= Helpers =======================

    private static void CheckPaging(string? search, int page)
    {
        if (page is < 1 or > 10_000) throw new ArgumentException("Page must be between 1 and 10000.");
        if (search is { Length: > 100 }) throw new ArgumentException("Search text is limited to 100 characters.");
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    // Save, turning a unique-index clash (two people saving the same name at once) into a field error.
    private async Task SaveAsync(string nameField, string duplicateMessage, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2627 or 2601 })
        {
            db.ChangeTracker.Clear();
            throw new ValidationFailedException(new Dictionary<string, string> { [nameField] = duplicateMessage });
        }
    }

    // Delete, turning a foreign-key clash (a reference we did not count) into a 409 instead of a 500.
    private async Task DeleteAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 547 })
        {
            db.ChangeTracker.Clear();
            throw new ConflictException("This record is still referenced by other data, so it cannot be deleted.");
        }
    }
}
