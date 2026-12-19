using System.Text.Json;
using Moq;
using OrderPilot.Api.Ai;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;
using OrderPilot.Core.Rag;

namespace OrderPilot.Tests;

// Tests the layer between the LLM and our services: tool registration, call recording,
// and turning validation errors into messages the model can read.
public class OrderToolsTests
{
    private readonly Mock<IOrderQueryService> _orders = new();
    private readonly Mock<IDocumentService> _documents = new();
    private readonly Mock<IOrderEntryService> _entry = new();
    private readonly OrderTools _tools;

    public OrderToolsTests() => _tools = new OrderTools(_orders.Object, _documents.Object, _entry.Object);

    [Fact]
    public void AsAITools_ExposesNineToolsWithStableNames()
    {
        var names = _tools.AsAITools().Select(t => t.Name).ToList();

        Assert.Equal(
            new[] { "get_top_customers", "get_unshipped_orders", "get_low_stock_items", "get_order_details", "get_sales_summary", "search_customers", "search_policies", "search_stock_items", "draft_order" },
            names);
    }

    [Fact]
    public async Task ToolCall_IsRecordedAndReported()
    {
        _orders.Setup(o => o.GetLowStockItemsAsync(10, It.IsAny<CancellationToken>()))
               .ReturnsAsync(new List<LowStockItem>());
        string? reported = null;
        _tools.OnToolCall = (name, _) => reported = name;

        await _tools.GetLowStockItems(10);

        Assert.Equal("get_low_stock_items", reported);
        Assert.Equal(new[] { "get_low_stock_items" }, _tools.CallsMade);
    }

    [Fact]
    public async Task InvalidArguments_ReturnErrorForTheModel_InsteadOfThrowing()
    {
        _orders.Setup(o => o.GetTopCustomersAsync("last-quarter", 500, It.IsAny<CancellationToken>()))
               .ThrowsAsync(new ArgumentOutOfRangeException("top", 500, "top must be between 1 and 50."));

        var result = await _tools.GetTopCustomers("last-quarter", 500);

        var json = JsonSerializer.Serialize(result);
        Assert.Contains("\"error\"", json);
        Assert.Contains("top must be between 1 and 50.", json);
    }

    [Fact]
    public async Task MissingOrder_ReturnsReadableError()
    {
        _orders.Setup(o => o.GetOrderDetailsAsync(999999, It.IsAny<CancellationToken>()))
               .ReturnsAsync((OrderDetails?)null);

        var json = JsonSerializer.Serialize(await _tools.GetOrderDetails(999999));

        Assert.Contains("Order 999999 does not exist.", json);
    }

    [Fact]
    public async Task SearchPolicies_ReturnsCitationAndText()
    {
        _documents.Setup(d => d.SearchAsync("return window", 4, It.IsAny<CancellationToken>()))
                  .ReturnsAsync(new List<PolicyChunk> { new(1, 1, "Returns Policy.pdf", 1, 0, "Standard goods may be returned within 30 days.", 0.12) });

        var json = JsonSerializer.Serialize(await _tools.SearchPolicies("return window"));

        Assert.Contains("Returns Policy.pdf p.1", json);
        Assert.Contains("within 30 days", json);
    }

    [Fact]
    public async Task DraftOrder_RaisesDraftForTheUi_AndSavesNothing()
    {
        var customer = new CustomerCredit(1012, "Tailspin Toys (Jessie, ND)", 8000m, 3900m);
        var check = new OrderCheck(customer, [], 0m, [], true, null);
        _entry.Setup(e => e.CheckAsync(It.IsAny<CheckOrderRequest>(), It.IsAny<CancellationToken>())).ReturnsAsync(check);
        OrderDraft? shown = null;
        _tools.OnDraft = d => shown = d;

        var json = JsonSerializer.Serialize(await _tools.DraftOrder(1012, [new OrderLineRequest(1, 20)], "TT-4471"));

        Assert.NotNull(shown);
        Assert.Equal("TT-4471", shown!.CustomerPurchaseOrder);
        Assert.Contains("NOT saved", json);
        _entry.Verify(e => e.CreateAsync(It.IsAny<CreateOrderRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
