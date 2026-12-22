using System.ComponentModel;
using ModelContextProtocol.Server;
using OrderPilot.Core.Abstractions;
using OrderPilot.Core.Models;
using OrderPilot.Core.Orders;
using OrderPilot.Core.Rag;      // IDocumentService (policy search)

namespace OrderPilot.Api.Mcp;

// Day 7: OrderPilot as an MCP SERVER. Any MCP client (Claude Code, Claude Desktop, VS Code, MCP Inspector)
// can discover and call these tools at http://localhost:5080/mcp.
// - The tools call the SAME services as the REST API and the in-app chat: same validation, same read-only
//   login for WideWorldImporters, same business rules.
// - Services arrive as method parameters from dependency injection; the SDK hides them from the tool's
//   JSON schema, so the client only sees the real arguments (name, period, top...).
// - Ordering is TWO steps, so a person approves before anything is saved:
//     preview_order  -> checks the order, returns a preview + previewToken. Saves NOTHING.
//     create_order   -> creates exactly the previewed order. MCP clients ask the user before calling it.
[McpServerToolType]
public static class OrderPilotMcpTools
{
    [McpServerTool(Name = "search_customers", ReadOnly = true), Description("Find customers whose name contains the text. Returns id, name, phone, city and credit limit.")]
    public static Task<object> SearchCustomers(McpCallRunner run, IOrderQueryService orders,
        [Description("Part of the customer name, at least 2 characters, e.g. 'Tailspin'.")] string name,
        CancellationToken ct)
        => run.Run("search_customers", new { name }, async () => await orders.SearchCustomersAsync(name, ct));

    [McpServerTool(Name = "get_top_customers", ReadOnly = true), Description("Top customers ranked by invoiced sales (USD) for a period.")]
    public static Task<object> GetTopCustomers(McpCallRunner run, IOrderQueryService orders,
        [Description("Period: last-quarter, this-quarter, last-month, last-30-days, ytd, last-year, 2015, 2016-Q1 or 2016-03.")] string period = "last-quarter",
        [Description("How many customers, 1-50.")] int top = 5,
        CancellationToken ct = default)
        => run.Run("get_top_customers", new { period, top }, async () => await orders.GetTopCustomersAsync(period, top, ct));

    [McpServerTool(Name = "get_unshipped_orders", ReadOnly = true), Description("Orders not invoiced/shipped yet, oldest first, with days waiting and value.")]
    public static Task<object> GetUnshippedOrders(McpCallRunner run, IOrderQueryService orders,
        [Description("Only orders waiting at least this many days, 0-365.")] int olderThanDays = 0,
        [Description("How many orders, 1-50.")] int top = 20,
        CancellationToken ct = default)
        => run.Run("get_unshipped_orders", new { olderThanDays, top }, async () => await orders.GetUnshippedOrdersAsync(olderThanDays, top, ct));

    [McpServerTool(Name = "get_low_stock_items", ReadOnly = true), Description("Stock items closest to or below their reorder level.")]
    public static Task<object> GetLowStockItems(McpCallRunner run, IOrderQueryService orders,
        [Description("How many items, 1-50.")] int top = 10,
        CancellationToken ct = default)
        => run.Run("get_low_stock_items", new { top }, async () => await orders.GetLowStockItemsAsync(top, ct));

    [McpServerTool(Name = "get_order_details", ReadOnly = true), Description("One WideWorldImporters sales order with its lines.")]
    public static Task<object> GetOrderDetails(McpCallRunner run, IOrderQueryService orders,
        [Description("The order number, e.g. 73595.")] int orderId,
        CancellationToken ct)
        => run.Run("get_order_details", new { orderId }, async () =>
            (object?)await orders.GetOrderDetailsAsync(orderId, ct) ?? throw new ArgumentException($"Order {orderId} does not exist."));

    [McpServerTool(Name = "get_sales_summary", ReadOnly = true), Description("Invoiced sales totals per month for a period (USD).")]
    public static Task<object> GetSalesSummary(McpCallRunner run, IOrderQueryService orders,
        [Description("Period, same formats as get_top_customers. Default ytd.")] string period = "ytd",
        CancellationToken ct = default)
        => run.Run("get_sales_summary", new { period }, async () => await orders.GetSalesSummaryAsync(period, ct));

    [McpServerTool(Name = "search_policies", ReadOnly = true), Description("Search the company's policy documents (returns, shipping, credit terms, supplier onboarding). Returns the most relevant passages with their source to cite.")]
    public static Task<object> SearchPolicies(McpCallRunner run, IDocumentService documents,
        [Description("The question in plain words, e.g. 'return window for damaged goods'.")] string question,
        [Description("How many passages, 1-10.")] int top = 4,
        CancellationToken ct = default)
        => run.Run("search_policies", new { question, top }, async () =>
        {
            var hits = await documents.SearchAsync(question, top, ct);
            return hits.Select(h => new { source = h.Citation, text = h.Content, distance = Math.Round(h.Distance, 3) }).ToList();
        });

    [McpServerTool(Name = "search_stock_items", ReadOnly = true), Description("Find stock items (products) whose name contains the text. Returns id, name, unit price and quantity on hand.")]
    public static Task<object> SearchStockItems(McpCallRunner run, IOrderEntryService entry,
        [Description("Part of the product name, at least 2 characters, e.g. 'rocket launcher'.")] string name,
        CancellationToken ct)
        => run.Run("search_stock_items", new { name }, async () => await entry.SearchStockItemsAsync(name, ct));

    // STEP 1 of 2. Saves nothing.
    [McpServerTool(Name = "preview_order", ReadOnly = true),
     Description("STEP 1 of 2: check a sales order and return a PREVIEW (prices, total, stock and credit warnings) plus a previewToken. " +
                 "Nothing is saved. Show the preview to the user and ask them to approve it before calling create_order. " +
                 "Get ids first with search_customers and search_stock_items.")]
    public static Task<object> PreviewOrder(McpCallRunner run, IOrderEntryService entry, McpOrderPreviews previews,
        [Description("Customer id from search_customers.")] int customerId,
        [Description("Order lines: stockItemId from search_stock_items and the quantity.")] OrderLineRequest[] lines,
        [Description("The customer's purchase order reference, if any (e.g. TT-4471).")] string? customerPurchaseOrder = null,
        [Description("Required-by date as yyyy-MM-dd, if any.")] string? requiredDate = null,
        CancellationToken ct = default)
        => run.Run("preview_order", new { customerId, lines, customerPurchaseOrder, requiredDate }, async () =>
        {
            DateOnly? due = null;
            if (!string.IsNullOrWhiteSpace(requiredDate))
                due = DateOnly.TryParse(requiredDate, out var d) ? d : throw new ArgumentException("requiredDate must be yyyy-MM-dd.");

            var check = await entry.CheckAsync(new CheckOrderRequest(customerId, lines), ct);
            var token = check.CanSave
                ? previews.Save(customerId, customerPurchaseOrder, due, lines)   // remembered for 15 minutes
                : (Guid?)null;

            return new
            {
                status = check.CanSave
                    ? "PREVIEW ONLY - nothing saved. Show this to the user; call create_order with previewToken only after they approve."
                    : "This order can't be created: " + check.BlockReason,
                previewToken = token,
                expiresInMinutes = token is null ? (int?)null : McpOrderPreviews.MinutesValid,
                customer = check.Customer.CustomerName,
                customerPurchaseOrder,
                requiredDate,
                lines = check.Lines.Select(l => new { l.StockItemName, l.Quantity, l.UnitPrice, l.LineTotal, l.Backordered }),
                total = check.Total,
                warnings = check.Warnings,
                canCreate = check.CanSave,
            };
        });

    // STEP 2 of 2. The only tool that writes, and it can only write what was previewed.
    [McpServerTool(Name = "create_order", ReadOnly = false, Destructive = false, Idempotent = true),
     Description("STEP 2 of 2: create the sales order shown by preview_order. Call ONLY after the user has seen the preview and approved it. " +
                 "Pass the previewToken; the order is created exactly as previewed. Calling it twice with the same token returns the same order.")]
    public static Task<object> CreateOrder(McpCallRunner run, IOrderEntryService entry, McpOrderPreviews previews,
        [Description("The previewToken returned by preview_order.")] Guid previewToken,
        CancellationToken ct)
        => run.Run("create_order", new { previewToken }, async () =>
        {
            var request = previews.Find(previewToken)
                ?? throw new ArgumentException("Unknown or expired previewToken. Call preview_order again and ask the user to approve it.");

            // Same idempotent API as the Confirm button: the token is the idempotency key.
            var created = await entry.CreateAsync(request, ct);
            return new
            {
                status = created.AlreadyExisted ? "Already created earlier with this token (no duplicate)." : "Created.",
                orderId = created.OrderId,
                customer = created.Check.Customer.CustomerName,
                total = created.Check.Total,
                viewIn = "OrderPilot > Traditional way > Sales orders",
            };
        });

    // ---------- Day 8: change a saved order, also preview first ----------

    [McpServerTool(Name = "preview_order_change", ReadOnly = true),
     Description("STEP 1 of 2 for CHANGING an existing OrderPilot order (required-by date, PO, quantities, removing or adding items). " +
                 "Returns before/after and a changeToken. Nothing is saved. Use this instead of preview_order when the order already exists, " +
                 "otherwise you create a duplicate. Show the change to the user and ask them to approve it before calling update_order.")]
    public static Task<object> PreviewOrderChange(McpCallRunner run, IOrderEntryService entry, McpOrderPreviews previews,
        [Description("The order number, e.g. 73652 (OrderPilot orders are 73650 and up).")] int orderId,
        [Description("New required-by date as yyyy-MM-dd. Omit to keep.")] string? requiredDate = null,
        [Description("New customer purchase order reference. Omit to keep.")] string? customerPurchaseOrder = null,
        [Description("Only lines that change: stockItemId and the NEW quantity. 0 removes the line; a new item is added.")] OrderLineRequest[]? lineChanges = null,
        CancellationToken ct = default)
        => run.Run("preview_order_change", new { orderId, requiredDate, customerPurchaseOrder, lineChanges }, async () =>
        {
            var preview = await entry.PreviewChangeAsync(orderId, customerPurchaseOrder, OrderChanges.ParseDate(requiredDate), lineChanges, ct)
                ?? throw new ArgumentException($"Order {orderId} is not an OrderPilot order.");
            var token = preview.CanSave ? previews.SaveChange(orderId, preview.Request) : (Guid?)null;
            return new
            {
                status = preview.CanSave
                    ? "PREVIEW ONLY - nothing saved. Show this to the user; call update_order with changeToken only after they approve."
                    : "This change can't be saved: " + preview.BlockReason,
                changeToken = token,
                expiresInMinutes = token is null ? (int?)null : McpOrderPreviews.MinutesValid,
                orderId,
                customer = preview.CustomerName,
                requiredDate = new { before = preview.RequiredDateBefore, after = preview.Request.RequiredDate },
                purchaseOrder = new { before = preview.PurchaseOrderBefore, after = preview.Request.CustomerPurchaseOrder },
                lineChanges = preview.Changes.Where(c => c.Change != "unchanged"),
                totalBefore = preview.TotalBefore,
                totalAfter = preview.Check.Total,
                warnings = preview.Check.Warnings,
            };
        });

    [McpServerTool(Name = "update_order", ReadOnly = false, Destructive = false, Idempotent = true),
     Description("STEP 2 of 2: apply the change shown by preview_order_change. Call ONLY after the user approved it. " +
                 "Fails if someone else changed the order since the preview (then preview again).")]
    public static Task<object> UpdateOrder(McpCallRunner run, IOrderEntryService entry, McpOrderPreviews previews,
        [Description("The changeToken returned by preview_order_change.")] Guid changeToken,
        CancellationToken ct)
        => run.Run("update_order", new { changeToken }, async () =>
        {
            var pending = previews.FindChange(changeToken)
                ?? throw new ArgumentException("Unknown or expired changeToken. Call preview_order_change again and ask the user to approve it.");
            if (pending.Applied is { } done)
                return new { status = "Already applied earlier with this token (not applied twice).", orderId = done.OrderId, total = done.Total };

            var updated = await entry.UpdateAsync(pending.OrderId, pending.Request, ct)
                ?? throw new ArgumentException($"Order {pending.OrderId} no longer exists.");
            pending.Applied = updated;
            return new { status = "Updated.", orderId = updated.OrderId, total = updated.Total, viewIn = "OrderPilot > Traditional way > Sales orders" };
        });
}
