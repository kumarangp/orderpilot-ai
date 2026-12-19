using System.Text.RegularExpressions;
using OrderPilot.Core.Models;

namespace OrderPilot.Core.MasterData;

// Pure field rules for the customer and item forms: no database, so they are unit-tested directly.
// Keys are the JSON (camelCase) field names, so React can show each message under its own input.
// Rules that need the database (unique names, IDs that must exist) live in the service.
public static partial class MasterDataValidator
{
    public static Dictionary<string, string> Validate(CustomerUpsert c)
    {
        var e = new Dictionary<string, string>();
        Text(e, "customerName", c.CustomerName, 100, required: true);
        Id(e, "customerCategoryId", c.CustomerCategoryId, "Select a category.");
        Text(e, "contactName", c.ContactName, 50, required: true);
        Text(e, "phoneNumber", c.PhoneNumber, 20, required: true);
        if (!e.ContainsKey("phoneNumber") && !PhoneRegex().IsMatch(c.PhoneNumber.Trim()))
            e["phoneNumber"] = "Use digits, spaces and ( ) + - only, at least 7 characters.";
        Text(e, "emailAddress", c.EmailAddress, 256, required: false);
        if (!e.ContainsKey("emailAddress") && !string.IsNullOrWhiteSpace(c.EmailAddress) && !EmailRegex().IsMatch(c.EmailAddress.Trim()))
            e["emailAddress"] = "Not a valid email address.";
        Id(e, "deliveryMethodId", c.DeliveryMethodId, "Select a delivery method.");
        Id(e, "deliveryCityId", c.DeliveryCityId, "Select a city from the list.");
        Text(e, "addressLine1", c.AddressLine1, 60, required: true);
        Text(e, "addressLine2", c.AddressLine2, 60, required: false);
        Text(e, "postalCode", c.PostalCode, 10, required: true);
        if (c.CreditLimit is < 0 or > 1_000_000) e["creditLimit"] = "Between 0 and 1,000,000, or empty for no limit.";
        if (c.PaymentDays is < 0 or > 90) e["paymentDays"] = "Between 0 and 90 days.";
        Text(e, "websiteUrl", c.WebsiteUrl, 256, required: false);
        if (!e.ContainsKey("websiteUrl") && !string.IsNullOrWhiteSpace(c.WebsiteUrl)
            && !Uri.TryCreate(c.WebsiteUrl.Trim(), UriKind.Absolute, out _))
            e["websiteUrl"] = "Use a full address, e.g. https://example.com";
        return e;
    }

    public static Dictionary<string, string> Validate(StockItemUpsert s)
    {
        var e = new Dictionary<string, string>();
        Text(e, "stockItemName", s.StockItemName, 100, required: true);
        Id(e, "supplierId", s.SupplierId, "Select a supplier.");
        Id(e, "unitPackageId", s.UnitPackageId, "Select a unit package.");
        Id(e, "outerPackageId", s.OuterPackageId, "Select an outer package.");
        Text(e, "brand", s.Brand, 50, required: false);
        Text(e, "size", s.Size, 20, required: false);
        Text(e, "barcode", s.Barcode, 50, required: false);
        Text(e, "binLocation", s.BinLocation, 20, required: false);
        if (s.UnitPrice is <= 0 or > 1_000_000) e["unitPrice"] = "More than 0 and at most 1,000,000.";
        if (s.RecommendedRetailPrice is < 0 or > 1_000_000) e["recommendedRetailPrice"] = "Between 0 and 1,000,000, or empty.";
        if (s.TaxRate is < 0 or > 100) e["taxRate"] = "Between 0 and 100.";
        if (s.TypicalWeightPerUnit is <= 0 or > 1000) e["typicalWeightPerUnit"] = "More than 0 and at most 1,000 kg.";
        if (s.LeadTimeDays is < 0 or > 365) e["leadTimeDays"] = "Between 0 and 365 days.";
        if (s.QuantityPerOuter is < 1 or > 10_000) e["quantityPerOuter"] = "Between 1 and 10,000.";
        if (s.QuantityOnHand is < 0 or > 10_000_000) e["quantityOnHand"] = "Between 0 and 10,000,000.";
        if (s.ReorderLevel is < 0 or > 10_000_000) e["reorderLevel"] = "Between 0 and 10,000,000.";
        if (s.TargetStockLevel < s.ReorderLevel) e["targetStockLevel"] = "Must be at least the reorder level.";
        return e;
    }

    private static void Text(Dictionary<string, string> e, string field, string? value, int max, bool required)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required) e[field] = "Required.";
            return;
        }
        if (value.Trim().Length > max) e[field] = $"At most {max} characters.";
    }

    private static void Id(Dictionary<string, string> e, string field, int id, string message)
    {
        if (id <= 0) e[field] = message;
    }

    [GeneratedRegex(@"^[0-9()+\- ]{7,20}$")]
    private static partial Regex PhoneRegex();

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();
}
