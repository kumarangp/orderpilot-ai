using System.ComponentModel;
using System.Text.Json;
using Microsoft.Extensions.AI;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;
using OrderPilot.Core.Rag;

namespace OrderPilot.Api.Ai;

// The six order tools + one policy-search tool (RAG), exposed to the LLM through function calling.
// - [Description] text is sent to the model as the tool's documentation: it decides WHEN to call
//   a tool and WHAT arguments to pass from these descriptions alone, so they are written carefully.
// - Every call goes through IOrderQueryService, so the model gets exactly the same validation,
//   read-only access and caching as the REST endpoints and the Data explorer.
// - SCOPED: one instance per chat request (it records which tools were called in that request).
public sealed class OrderTools(IOrderQueryService orders, IDocumentService documents, IOrderEntryService entry)
{
    private readonly List<string> _calls = [];

    /// <summary>Raised whenever the model calls a tool, so the UI can show it live.</summary>
    public Action<string, string>? OnToolCall { get; set; }

    /// <summary>Raised when the model prepares an order draft, so the UI can show it with a Confirm button.</summary>
    public Action<OrderDraft>? OnDraft { get; set; }

    /// <summary>Names of the tools called during this request (for the audit log).</summary>
    public IReadOnlyList<string> CallsMade => _calls;

    public IList<AITool> AsAITools() =>
    [
        AIFunctionFactory.Create(GetTopCustomers, "get_top_customers"),
        AIFunctionFactory.Create(GetUnshippedOrders, "get_unshipped_orders"),
        AIFunctionFactory.Create(GetLowStockItems, "get_low_stock_items"),
        AIFunctionFactory.Create(GetOrderDetails, "get_order_details"),
        AIFunctionFactory.Create(GetSalesSummary, "get_sales_summary"),
        AIFunctionFactory.Create(SearchCustomers, "search_customers"),
        AIFunctionFactory.Create(SearchPolicies, "search_policies"),
        AIFunctionFactory.Create(SearchStockItems, "search_stock_items"),
        AIFunctionFactory.Create(DraftOrder, "draft_order"),
    ];

    [Description("Top customers ranked by invoiced sales (USD) for a period.")]
    public Task<object> GetTopCustomers(
        [Description("Period: last-quarter, this-quarter, last-month, this-month, last-N-days (e.g. last-30-days), ytd, last-year, a year like 2015, a quarter like 2016-Q1, or a month like 2016-03.")] string period = "last-quarter",
        [Description("How many customers to return, 1-50.")] int top = 5,
        CancellationToken ct = default)
        => Run("get_top_customers", new { period, top }, async () => await orders.GetTopCustomersAsync(period, top, ct));

    [Description("Orders that have not been invoiced/shipped yet, oldest first, with days waiting and order value.")]
    public Task<object> GetUnshippedOrders(
        [Description("Only orders waiting at least this many days, 0-365.")] int olderThanDays = 0,
        [Description("How many orders to return, 1-50.")] int top = 20,
        CancellationToken ct = default)
        => Run("get_unshipped_orders", new { olderThanDays, top }, async () => await orders.GetUnshippedOrdersAsync(olderThanDays, top, ct));

    [Description("Stock items closest to or below their reorder level (quantity on hand vs reorder level).")]
    public Task<object> GetLowStockItems(
        [Description("How many items to return, 1-50.")] int top = 10,
        CancellationToken ct = default)
        => Run("get_low_stock_items", new { top }, async () => await orders.GetLowStockItemsAsync(top, ct));

    [Description("One sales order with header (customer, dates, PO number, invoiced or not) and its lines.")]
    public Task<object> GetOrderDetails(
        [Description("The order number, e.g. 73595.")] int orderId,
        CancellationToken ct = default)
        => Run("get_order_details", new { orderId }, async () =>
            (object?)await orders.GetOrderDetailsAsync(orderId, ct) ?? new { error = $"Order {orderId} does not exist." });

    [Description("Invoiced sales totals per month for a period (USD).")]
    public Task<object> GetSalesSummary(
        [Description("Period, same formats as get_top_customers. Default: ytd.")] string period = "ytd",
        CancellationToken ct = default)
        => Run("get_sales_summary", new { period }, async () => await orders.GetSalesSummaryAsync(period, ct));

    [Description("Find customers whose name contains the given text. Use it to get a customer's id, city, phone or credit limit.")]
    public Task<object> SearchCustomers(
        [Description("Part of the customer name, at least 2 characters, e.g. 'Tailspin'.")] string name,
        CancellationToken ct = default)
        => Run("search_customers", new { name }, async () => await orders.SearchCustomersAsync(name, ct));

    [Description("Search the company's policy documents (returns, shipping, credit terms, supplier onboarding) and return the most relevant passages with their source. Use it for any question about rules, policies, terms or procedures.")]
    public Task<object> SearchPolicies(
        [Description("The question or topic in plain words, e.g. 'return window for damaged goods'.")] string question,
        [Description("How many passages to return, 1-10.")] int top = 4,
        CancellationToken ct = default)
        => Run("search_policies", new { question, top }, async () =>
        {
            var hits = await documents.SearchAsync(question, top, ct);
            if (hits.Count == 0) return new { error = "No policy documents are indexed yet." };
            // Only what the model needs: the citation to quote, the text, and how close it matched.
            return hits.Select(h => new { source = h.Citation, text = h.Content, distance = Math.Round(h.Distance, 3) }).ToList();
        });

    [Description("Find stock items (products) whose name contains the given text. Returns id, name, unit price and quantity on hand. Use it to turn product names from an email into stock item ids.")]
    public Task<object> SearchStockItems(
        [Description("Part of the product name, at least 2 characters, e.g. 'rocket launcher'.")] string name,
        CancellationToken ct = default)
        => Run("search_stock_items", new { name }, async () => await entry.SearchStockItemsAsync(name, ct));

    // HUMAN IN THE LOOP: this tool cannot save anything. It checks the order with the same rules as the
    // manual screen and shows a DRAFT in the chat; only the user's Confirm click creates the order.
    [Description("Prepare a DRAFT sales order for the user to review. It is NOT saved: the user confirms it on screen. Get the ids first with search_customers and search_stock_items. Returns prices, total, stock warnings and whether credit allows it.")]
    public Task<object> DraftOrder(
        [Description("Customer id from search_customers.")] int customerId,
        [Description("Order lines: stockItemId from search_stock_items and the quantity.")] OrderLineRequest[] lines,
        [Description("The customer's purchase order reference, if given (e.g. TT-4471).")] string? customerPurchaseOrder = null,
        [Description("Required-by date as yyyy-MM-dd, if given.")] string? requiredDate = null,
        CancellationToken ct = default)
        => Run("draft_order", new { customerId, lines, customerPurchaseOrder, requiredDate }, async () =>
        {
            var check = await entry.CheckAsync(new CheckOrderRequest(customerId, lines), ct);
            OnDraft?.Invoke(new OrderDraft(customerId, customerPurchaseOrder, requiredDate, lines, check));
            return new
            {
                status = "Draft shown to the user with a Confirm button. NOT saved yet.",
                customer = check.Customer.CustomerName,
                total = check.Total,
                canSave = check.CanSave,
                blockReason = check.BlockReason,
                warnings = check.Warnings,
                lines = check.Lines.Select(l => new { l.StockItemName, l.Quantity, l.UnitPrice, l.LineTotal, l.Backordered }),
            };
        });

    // Records the call, runs it, and turns validation errors into a message the MODEL can read
    // and correct itself with (e.g. "top must be between 1 and 50"), instead of failing the chat.
    private async Task<object> Run(string name, object args, Func<Task<object>> action)
    {
        _calls.Add(name);
        OnToolCall?.Invoke(name, JsonSerializer.Serialize(args));
        try
        {
            return await action();
        }
        catch (ArgumentException ex)
        {
            return new { error = ex.Message.Split('\n')[0].Trim() };
        }
    }
}
