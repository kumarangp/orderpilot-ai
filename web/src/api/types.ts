// These shapes match the C# models in OrderPilot.Core/Models/SystemStatus.cs
export interface DbStatus {
  customers: number
  orders: number
  stockItems: number
  latestOrderDate: string
  readOnlyLogin: boolean
  orderPilotDbReady: boolean
}

export interface AiStatus {
  provider: string
  model: string
  reply: string
  durationMs: number
  totalTokens: number | null
}

// ---------- Day 2: order tools (match OrderPilot.Core/Models/OrderModels.cs) ----------
export interface DateRange {
  from: string
  to: string
  label: string
}

export interface ToolResult<T> {
  data: T
  period: DateRange
}

export interface CustomerSales {
  customerId: number
  customerName: string
  totalSales: number
  invoiceCount: number
}

export interface UnshippedOrder {
  orderId: number
  customerId: number
  customerName: string
  orderDate: string
  expectedDeliveryDate: string
  daysWaiting: number
  orderValue: number
}

export interface LowStockItem {
  stockItemId: number
  stockItemName: string
  quantityOnHand: number
  reorderLevel: number
  targetStockLevel: number
  belowReorderLevel: boolean
}

export interface SalesSummaryRow {
  year: number
  month: number
  totalSales: number
  invoiceCount: number
}

export interface CustomerLookup {
  customerId: number
  customerName: string
  phoneNumber: string
  cityName: string
  creditLimit: number | null
}

export interface OrderDetails {
  header: {
    orderId: number
    customerId: number
    customerName: string
    orderDate: string
    expectedDeliveryDate: string
    customerPurchaseOrderNumber: string | null
    isInvoiced: boolean
  }
  lines: { stockItemId: number; description: string; quantity: number; unitPrice: number; lineTotal: number }[]
  orderTotal: number
}

// ---------- Day 4: documents / RAG (match OrderPilot.Core/Models/DocumentModels.cs) ----------
export interface DocumentInfo {
  id: number
  fileName: string
  pageCount: number | null
  status: 'Queued' | 'Embedding' | 'Indexed' | 'Failed'
  chunkCount: number
  embeddedCount: number
  uploadedAtUtc: string
}

export interface PolicyChunk {
  chunkId: number
  documentId: number
  fileName: string
  pageNumber: number | null
  chunkIndex: number
  content: string
  distance: number
  citation: string
}

// ---------- Day 5: order entry (match OrderPilot.Core/Models/OrderEntryModels.cs) ----------
export interface OrderLineRequest {
  stockItemId: number
  quantity: number
}

export interface StockItemLookup {
  stockItemId: number
  stockItemName: string
  unitPrice: number
  quantityOnHand: number
}

export interface CustomerCredit {
  customerId: number
  customerName: string
  creditLimit: number | null
  outstanding: number
  isOnCreditHold: boolean   // Day 6
  paymentDays: number       // Day 6
  available: number | null
}

export interface CheckedLine {
  stockItemId: number
  stockItemName: string
  quantity: number
  unitPrice: number
  lineTotal: number
  quantityOnHand: number
  backordered: number
}

export interface OrderCheck {
  customer: CustomerCredit
  lines: CheckedLine[]
  total: number
  warnings: string[]
  canSave: boolean
  blockReason: string | null
}

export interface CreatedOrder {
  orderId: number
  alreadyExisted: boolean
  check: OrderCheck
}

export interface OrderDraft {
  customerId: number
  customerPurchaseOrder: string | null
  requiredDate: string | null
  lines: OrderLineRequest[]
  check: OrderCheck
}

// ---------- Day 6: master data + reports (match MasterDataModels.cs / ReportModels.cs) ----------
export interface LookupItem {
  id: number
  name: string
}

export interface PagedResult<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

export interface DeleteCheck {
  canDelete: boolean
  reason: string | null
}

export interface MasterLookups {
  customerCategories: LookupItem[]
  deliveryMethods: LookupItem[]
  headOffices: LookupItem[]
  suppliers: LookupItem[]
  colors: LookupItem[]
  packageTypes: LookupItem[]
}

export interface CityLookup {
  cityId: number
  name: string
}

export interface CustomerListRow {
  customerId: number
  customerName: string
  category: string
  city: string
  creditLimit: number | null
  billTo: string
  isOnCreditHold: boolean
}

export interface CustomerUpsert {
  customerName: string
  customerCategoryId: number
  billToCustomerId: number | null
  contactName: string
  phoneNumber: string
  emailAddress: string | null
  deliveryMethodId: number
  deliveryCityId: number
  addressLine1: string
  addressLine2: string | null
  postalCode: string
  creditLimit: number | null
  paymentDays: number
  isOnCreditHold: boolean
  websiteUrl: string | null
}

export interface CustomerDetails extends CustomerUpsert {
  customerId: number
  deliveryCityName: string
}

export interface StockItemListRow {
  stockItemId: number
  stockItemName: string
  supplier: string
  unitPackage: string
  unitPrice: number
  quantityOnHand: number
  reorderLevel: number
}

export interface StockItemUpsert {
  stockItemName: string
  supplierId: number
  colorId: number | null
  unitPackageId: number
  outerPackageId: number
  brand: string | null
  size: string | null
  barcode: string | null
  unitPrice: number
  recommendedRetailPrice: number | null
  taxRate: number
  typicalWeightPerUnit: number
  leadTimeDays: number
  quantityPerOuter: number
  isChillerStock: boolean
  quantityOnHand: number
  reorderLevel: number
  targetStockLevel: number
  binLocation: string | null
}

export interface StockItemDetails extends StockItemUpsert {
  stockItemId: number
}

export interface SalesOrderLineView {
  stockItemId: number
  stockItemName: string
  quantity: number
  unitPrice: number
  lineTotal: number
}

export interface SalesOrderView {
  orderId: number
  createdAtUtc: string
  customerId: number
  customerName: string
  customerPurchaseOrder: string | null
  requiredDate: string | null
  source: 'Manual' | 'AI'
  entrySeconds: number | null
  entryClicks: number | null
  total: number
  lines: SalesOrderLineView[]
  modifiedAtUtc: string | null   // Day 8
}

export interface OrderRegister {
  orders: SalesOrderView[]
  count: number
  total: number
}

export interface CustomerSalesTotal {
  customerId: number
  customerName: string
  orders: number
  total: number
}

export interface EntryEffort {
  source: 'Manual' | 'AI'
  orders: number
  ordersWithEffort: number
  averageSeconds: number | null
  averageClicks: number | null
}

export interface ReorderRow {
  stockItemId: number
  stockItemName: string
  supplier: string
  quantityOnHand: number
  reorderLevel: number
  targetStockLevel: number
  quantityPerOuter: number
  suggestedQuantity: number
}

// ---------- Day 7: AI audit dashboard (match AuditModels.cs) ----------
export interface AuditEntry {
  id: number
  createdAtUtc: string
  source: string                 // AI provider of the chat (e.g. Gemini) or "MCP"
  question: string
  toolsUsed: string | null
  model: string
  inputTokens: number | null
  outputTokens: number | null
  durationMs: number
  succeeded: boolean
  errorMessage: string | null
}

export interface NameCount {
  name: string
  count: number
}

export interface DailyRequests {
  date: string
  succeeded: number
  failed: number
}

export interface AuditSummary {
  days: number
  requests: number
  failed: number
  averageDurationMs: number | null
  p95DurationMs: number | null
  inputTokens: number
  outputTokens: number
  bySource: NameCount[]
  toolUsage: NameCount[]
  daily: DailyRequests[]
}

// ---------- Day 8: changing a saved order (match OrderEntryModels.cs) ----------
export interface UpdateOrderRequest {
  rowVersion: string
  customerPurchaseOrder: string | null
  requiredDate: string | null
  lines: OrderLineRequest[]
}

export interface EditableOrder {
  orderId: number
  customerId: number
  customerName: string
  customerPurchaseOrder: string | null
  requiredDate: string | null
  source: 'Manual' | 'AI'
  rowVersion: string
  createdAtUtc: string
  modifiedAtUtc: string | null
  lines: SalesOrderLineView[]
  total: number
}

export interface LineChange {
  stockItemId: number
  stockItemName: string
  quantityBefore: number | null
  quantityAfter: number | null
  change: 'added' | 'changed' | 'removed' | 'unchanged'
}

export interface OrderUpdatePreview {
  orderId: number
  customerName: string
  request: UpdateOrderRequest
  purchaseOrderBefore: string | null
  requiredDateBefore: string | null
  totalBefore: number
  changes: LineChange[]
  hasChanges: boolean
  check: OrderCheck
  canSave: boolean
  blockReason: string | null
}

export interface UpdatedOrder {
  orderId: number
  total: number
  rowVersion: string
}

// ---------- Day 9: AI evaluation (match EvalModels.cs) ----------
export interface EvalCaseInfo {
  id: string
  category: string
  question: string
  expectations: string[]
}

export interface EvalCheck {
  name: string
  passed: boolean
  detail: string
}

export interface EvalCaseResult {
  caseId: string
  category: string
  question: string
  passed: boolean
  checks: EvalCheck[]
  tools: string[]
  answer: string
  tokens: number | null
  durationMs: number
  error: string | null
}

export interface EvalRunSummary {
  runId: number
  startedAtUtc: string
  finishedAtUtc: string | null
  status: 'Running' | 'Completed' | 'Interrupted'
  model: string
  total: number
  done: number
  passed: number
}

export interface EvalRunDetails {
  run: EvalRunSummary
  results: EvalCaseResult[]
}
