namespace OrderPilot.Core.Models;

// ---------- Shared ----------
public sealed record LookupItem(int Id, string Name);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Total, int Page, int PageSize);

/// <summary>Answer to "may I delete this?" so the UI can explain BEFORE the user confirms.</summary>
public sealed record DeleteCheck(bool CanDelete, string? Reason);

/// <summary>Everything the customer and item forms need for their dropdowns, in one call.</summary>
public sealed record MasterLookups(
    IReadOnlyList<LookupItem> CustomerCategories,
    IReadOnlyList<LookupItem> DeliveryMethods,
    IReadOnlyList<LookupItem> HeadOffices,      // customers that bill to themselves
    IReadOnlyList<LookupItem> Suppliers,
    IReadOnlyList<LookupItem> Colors,
    IReadOnlyList<LookupItem> PackageTypes);

// ---------- Customers ----------
// What the form sends for create and update. BillToCustomerId null = this customer is a head office.
public sealed record CustomerUpsert(
    string CustomerName,
    int CustomerCategoryId,
    int? BillToCustomerId,
    string ContactName,
    string PhoneNumber,
    string? EmailAddress,
    int DeliveryMethodId,
    int DeliveryCityId,
    string AddressLine1,
    string? AddressLine2,
    string PostalCode,
    decimal? CreditLimit,
    int PaymentDays,
    bool IsOnCreditHold,
    string? WebsiteUrl);

public sealed record CustomerDetails(
    int CustomerId,
    string CustomerName,
    int CustomerCategoryId,
    int? BillToCustomerId,
    string ContactName,
    string PhoneNumber,
    string? EmailAddress,
    int DeliveryMethodId,
    int DeliveryCityId,
    string DeliveryCityName,
    string AddressLine1,
    string? AddressLine2,
    string PostalCode,
    decimal? CreditLimit,
    int PaymentDays,
    bool IsOnCreditHold,
    string? WebsiteUrl);

public sealed record CustomerListRow(
    int CustomerId,
    string CustomerName,
    string Category,
    string City,
    decimal? CreditLimit,
    string BillTo,                 // "Head office" or the head office's name
    bool IsOnCreditHold);

public sealed record CityLookup(int CityId, string Name);   // "Lisco, NE"

// ---------- Stock items ----------
public sealed record StockItemUpsert(
    string StockItemName,
    int SupplierId,
    int? ColorId,
    int UnitPackageId,
    int OuterPackageId,
    string? Brand,
    string? Size,
    string? Barcode,
    decimal UnitPrice,
    decimal? RecommendedRetailPrice,
    decimal TaxRate,
    decimal TypicalWeightPerUnit,
    int LeadTimeDays,
    int QuantityPerOuter,
    bool IsChillerStock,
    int QuantityOnHand,
    int ReorderLevel,
    int TargetStockLevel,
    string? BinLocation);

public sealed record StockItemDetails(
    int StockItemId,
    string StockItemName,
    int SupplierId,
    int? ColorId,
    int UnitPackageId,
    int OuterPackageId,
    string? Brand,
    string? Size,
    string? Barcode,
    decimal UnitPrice,
    decimal? RecommendedRetailPrice,
    decimal TaxRate,
    decimal TypicalWeightPerUnit,
    int LeadTimeDays,
    int QuantityPerOuter,
    bool IsChillerStock,
    int QuantityOnHand,
    int ReorderLevel,
    int TargetStockLevel,
    string? BinLocation);

public sealed record StockItemListRow(
    int StockItemId,
    string StockItemName,
    string Supplier,
    string UnitPackage,
    decimal UnitPrice,
    int QuantityOnHand,
    int ReorderLevel);
