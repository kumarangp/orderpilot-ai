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
