namespace OrderPilot.Api.Data.Wwi;

// EF Core entity classes for the parts of WideWorldImporters we READ.
// Only the columns we use are mapped; EF ignores the rest of each table.
// Property names match the database column names, so no extra column mapping is needed.

public sealed class Customer
{
    public int CustomerID { get; set; }
    public string CustomerName { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public int DeliveryCityID { get; set; }
    public decimal? CreditLimit { get; set; }
    public bool IsOnCreditHold { get; set; }             // Day 6: credit hold blocks new orders
    public int PaymentDays { get; set; }

    public City DeliveryCity { get; set; } = null!;
}

public sealed class City
{
    public int CityID { get; set; }
    public string CityName { get; set; } = "";
}

public sealed class Order
{
    public int OrderID { get; set; }
    public int CustomerID { get; set; }
    public DateOnly OrderDate { get; set; }              // SQL "date" maps to DateOnly in EF Core 8+
    public DateOnly ExpectedDeliveryDate { get; set; }
    public string? CustomerPurchaseOrderNumber { get; set; }

    public Customer Customer { get; set; } = null!;
    public List<OrderLine> Lines { get; set; } = [];
}

public sealed class OrderLine
{
    public int OrderLineID { get; set; }
    public int OrderID { get; set; }
    public int StockItemID { get; set; }
    public string Description { get; set; } = "";
    public int Quantity { get; set; }
    public decimal? UnitPrice { get; set; }              // nullable in WideWorldImporters

    public Order Order { get; set; } = null!;
}

public sealed class Invoice
{
    public int InvoiceID { get; set; }
    public int CustomerID { get; set; }
    public int? OrderID { get; set; }
    public DateOnly InvoiceDate { get; set; }

    public Customer Customer { get; set; } = null!;
    public List<InvoiceLine> Lines { get; set; } = [];
}

public sealed class InvoiceLine
{
    public int InvoiceLineID { get; set; }
    public int InvoiceID { get; set; }
    public int StockItemID { get; set; }
    public decimal ExtendedPrice { get; set; }

    public Invoice Invoice { get; set; } = null!;
}

public sealed class StockItem
{
    public int StockItemID { get; set; }
    public string StockItemName { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int SupplierID { get; set; }                  // Day 6: stock reorder report
    public int QuantityPerOuter { get; set; }

    public StockItemHolding? Holding { get; set; }
    public Supplier Supplier { get; set; } = null!;
}

public sealed class Supplier
{
    public int SupplierID { get; set; }
    public string SupplierName { get; set; } = "";
}

public sealed class StockItemHolding
{
    public int StockItemID { get; set; }
    public int QuantityOnHand { get; set; }
    public int ReorderLevel { get; set; }
    public int TargetStockLevel { get; set; }

    public StockItem StockItem { get; set; } = null!;
}

// Customer ledger: invoices, payments and credits. OutstandingBalance > 0 = money still owed.
public sealed class CustomerTransaction
{
    public int CustomerTransactionID { get; set; }
    public int CustomerID { get; set; }
    public decimal OutstandingBalance { get; set; }
}
