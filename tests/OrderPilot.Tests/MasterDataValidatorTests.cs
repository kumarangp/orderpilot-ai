using OrderPilot.Core.MasterData;
using OrderPilot.Core.Models;

namespace OrderPilot.Tests;

// Field rules for the Master screens (customers, items). Pure functions, so no database or mocks.
public class MasterDataValidatorTests
{
    private static CustomerUpsert ValidCustomer() => new(
        CustomerName: "Contoso Toys (Head Office)", CustomerCategoryId: 3, BillToCustomerId: null,
        ContactName: "Ravi Gupta", PhoneNumber: "(201) 555-0100", EmailAddress: "ravi@contoso.example",
        DeliveryMethodId: 3, DeliveryCityId: 242, AddressLine1: "Unit 21, 1350 Nasrin Street", AddressLine2: null,
        PostalCode: "90132", CreditLimit: 3000m, PaymentDays: 7, IsOnCreditHold: false, WebsiteUrl: "https://contoso.example");

    private static StockItemUpsert ValidItem() => new(
        StockItemName: "USB robot arm (Gray)", SupplierId: 2, ColorId: 12, UnitPackageId: 7, OuterPackageId: 6,
        Brand: null, Size: null, Barcode: null, UnitPrice: 25m, RecommendedRetailPrice: 37.38m, TaxRate: 15m,
        TypicalWeightPerUnit: 0.4m, LeadTimeDays: 14, QuantityPerOuter: 24, IsChillerStock: false,
        QuantityOnHand: 100, ReorderLevel: 50, TargetStockLevel: 200, BinLocation: "L-2");

    [Fact]
    public void ValidCustomer_HasNoErrors() => Assert.Empty(MasterDataValidator.Validate(ValidCustomer()));

    [Fact]
    public void MissingRequiredCustomerFields_AreReportedByJsonFieldName()
    {
        var errors = MasterDataValidator.Validate(ValidCustomer() with
        {
            CustomerName = " ", ContactName = "", CustomerCategoryId = 0, DeliveryCityId = 0,
        });

        Assert.Equal("Required.", errors["customerName"]);
        Assert.Equal("Required.", errors["contactName"]);
        Assert.True(errors.ContainsKey("customerCategoryId"));
        Assert.True(errors.ContainsKey("deliveryCityId"));
    }

    [Theory]
    [InlineData("12345")]            // too short
    [InlineData("call me maybe")]    // letters
    public void BadPhone_IsRejected(string phone) =>
        Assert.True(MasterDataValidator.Validate(ValidCustomer() with { PhoneNumber = phone }).ContainsKey("phoneNumber"));

    [Fact]
    public void BadEmail_IsRejected_EmptyEmailIsFine()
    {
        Assert.True(MasterDataValidator.Validate(ValidCustomer() with { EmailAddress = "not-an-email" }).ContainsKey("emailAddress"));
        Assert.Empty(MasterDataValidator.Validate(ValidCustomer() with { EmailAddress = null }));
    }

    [Fact]
    public void CreditLimit_NullMeansNoLimit_NegativeIsRejected()
    {
        Assert.Empty(MasterDataValidator.Validate(ValidCustomer() with { CreditLimit = null }));
        Assert.True(MasterDataValidator.Validate(ValidCustomer() with { CreditLimit = -1 }).ContainsKey("creditLimit"));
    }

    [Fact]
    public void PaymentDays_OutsideZeroTo90_IsRejected() =>
        Assert.True(MasterDataValidator.Validate(ValidCustomer() with { PaymentDays = 120 }).ContainsKey("paymentDays"));

    [Fact]
    public void TooLongName_IsRejected() =>
        Assert.Equal("At most 100 characters.",
            MasterDataValidator.Validate(ValidCustomer() with { CustomerName = new string('x', 101) })["customerName"]);

    [Fact]
    public void ValidItem_HasNoErrors() => Assert.Empty(MasterDataValidator.Validate(ValidItem()));

    [Fact]
    public void ItemPriceMustBePositive_AndTargetAtLeastReorderLevel()
    {
        var errors = MasterDataValidator.Validate(ValidItem() with { UnitPrice = 0, TargetStockLevel = 10 });

        Assert.True(errors.ContainsKey("unitPrice"));
        Assert.Equal("Must be at least the reorder level.", errors["targetStockLevel"]);
    }

    [Fact]
    public void ItemMissingSupplierAndPackages_IsRejected()
    {
        var errors = MasterDataValidator.Validate(ValidItem() with { SupplierId = 0, UnitPackageId = 0, OuterPackageId = 0 });

        Assert.Equal(new[] { "outerPackageId", "supplierId", "unitPackageId" }, errors.Keys.Order().ToArray());
    }
}
