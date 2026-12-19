// Display helpers shared by the Traditional way pages.
export const usd = (n: number | null | undefined) =>
  n == null ? '—' : n.toLocaleString('en-US', { style: 'currency', currency: 'USD' })

export const num = (n: number) => n.toLocaleString('en-US')

export const localDate = (isoUtc: string) =>
  new Date(isoUtc.endsWith('Z') ? isoUtc : `${isoUtc}Z`).toLocaleDateString('en-CA')   // yyyy-mm-dd, local time

// Form inputs hold strings; the API wants numbers or null.
export const toNumberOrNull = (s: string) => (s.trim() === '' ? null : Number(s))
export const toNumber = (s: string) => (s.trim() === '' ? 0 : Number(s))
