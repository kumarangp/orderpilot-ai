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
