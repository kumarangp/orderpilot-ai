import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError, postJson, putJson } from '../../api/client'
import { toNumber, toNumberOrNull } from '../../api/format'
import type { MasterLookups, StockItemDetails, StockItemUpsert } from '../../api/types'
import { Field } from '../../components/Field'
import { PageHead } from '../../components/PageHead'
import { useApi } from '../../hooks/useApi'

type Text = Record<
  | 'stockItemName' | 'supplierId' | 'colorId' | 'unitPackageId' | 'outerPackageId' | 'brand' | 'size' | 'barcode'
  | 'unitPrice' | 'recommendedRetailPrice' | 'taxRate' | 'typicalWeightPerUnit' | 'leadTimeDays' | 'quantityPerOuter'
  | 'quantityOnHand' | 'reorderLevel' | 'targetStockLevel' | 'binLocation', string>

const EMPTY: Text = {
  stockItemName: '', supplierId: '', colorId: '', unitPackageId: '', outerPackageId: '', brand: '', size: '', barcode: '',
  unitPrice: '', recommendedRetailPrice: '', taxRate: '15', typicalWeightPerUnit: '', leadTimeDays: '14', quantityPerOuter: '1',
  quantityOnHand: '0', reorderLevel: '0', targetStockLevel: '0', binLocation: '',
}

const str = (v: number | string | null) => (v == null ? '' : String(v))

const fromDetails = (d: StockItemDetails): Text => ({
  stockItemName: d.stockItemName, supplierId: str(d.supplierId), colorId: str(d.colorId),
  unitPackageId: str(d.unitPackageId), outerPackageId: str(d.outerPackageId), brand: str(d.brand), size: str(d.size),
  barcode: str(d.barcode), unitPrice: str(d.unitPrice), recommendedRetailPrice: str(d.recommendedRetailPrice),
  taxRate: str(d.taxRate), typicalWeightPerUnit: str(d.typicalWeightPerUnit), leadTimeDays: str(d.leadTimeDays),
  quantityPerOuter: str(d.quantityPerOuter), quantityOnHand: str(d.quantityOnHand), reorderLevel: str(d.reorderLevel),
  targetStockLevel: str(d.targetStockLevel), binLocation: str(d.binLocation),
})

const toRequest = (t: Text, chiller: boolean): StockItemUpsert => ({
  stockItemName: t.stockItemName,
  supplierId: toNumber(t.supplierId),
  colorId: toNumberOrNull(t.colorId),
  unitPackageId: toNumber(t.unitPackageId),
  outerPackageId: toNumber(t.outerPackageId),
  brand: t.brand.trim() || null,
  size: t.size.trim() || null,
  barcode: t.barcode.trim() || null,
  unitPrice: toNumber(t.unitPrice),
  recommendedRetailPrice: toNumberOrNull(t.recommendedRetailPrice),
  taxRate: toNumber(t.taxRate),
  typicalWeightPerUnit: toNumber(t.typicalWeightPerUnit),
  leadTimeDays: toNumber(t.leadTimeDays),
  quantityPerOuter: toNumber(t.quantityPerOuter),
  isChillerStock: chiller,
  quantityOnHand: toNumber(t.quantityOnHand),
  reorderLevel: toNumber(t.reorderLevel),
  targetStockLevel: toNumber(t.targetStockLevel),
  binLocation: t.binLocation.trim() || null,
})

// Master > Items > New / Edit.
export default function ItemFormPage() {
  const { id } = useParams()
  const isNew = id === undefined
  const navigate = useNavigate()
  const lookups = useApi<MasterLookups>('/master/lookups')
  const existing = useApi<StockItemDetails>(isNew ? null : `/master/items/${id}`)

  const [form, setForm] = useState<Text>(EMPTY)
  const [chiller, setChiller] = useState(false)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  useEffect(() => {
    if (!existing.data) return
    setForm(fromDetails(existing.data))
    setChiller(existing.data.isChillerStock)
  }, [existing.data])

  const set = (key: keyof Text) => (e: { target: { value: string } }) => {
    setForm((f) => ({ ...f, [key]: e.target.value }))
    setErrors((er) => ({ ...er, [key]: '' }))
  }

  // A text input bound to one key, so the JSX below stays short.
  const input = (key: keyof Text, type = 'text', extra: Record<string, string | number> = {}) => (
    <input className="input" type={type} value={form[key]} onChange={set(key)} {...extra} />
  )
  const select = (key: keyof Text, options: { id: number; name: string }[] | undefined, first: string) => (
    <select className="input" value={form[key]} onChange={set(key)}>
      <option value="">{first}</option>
      {options?.map((o) => <option key={o.id} value={o.id}>{o.name}</option>)}
    </select>
  )

  const save = async (e: FormEvent) => {
    e.preventDefault()
    setSaving(true); setMessage(null)
    try {
      const body = toRequest(form, chiller)
      if (isNew) {
        const created = await postJson<{ id: number }>('/master/items', body)
        navigate('/manual/items', { state: { flash: `Item #${created.id} created: ${body.stockItemName.trim()}` } })
      } else {
        await putJson(`/master/items/${id}`, body)
        navigate('/manual/items', { state: { flash: `Item #${id} updated: ${body.stockItemName.trim()}` } })
      }
    } catch (err) {
      if (err instanceof ApiError && Object.keys(err.fieldErrors).length > 0) {
        setErrors(err.fieldErrors)
        setMessage('Please correct the highlighted fields.')
      } else {
        setMessage(err instanceof Error ? err.message : String(err))
      }
    } finally {
      setSaving(false)
    }
  }

  if (!isNew && existing.error) return <p className="err">{existing.error}</p>
  const l = lookups.data

  return (
    <>
      <PageHead group="Master" title={isNew ? 'New item' : `Edit item #${id}`} sub="Fields marked * are required." />
      <form className="panel form" onSubmit={(e) => void save(e)} noValidate>
        <h3>Item</h3>
        <div className="form-grid">
          <Field label="Item name" required error={errors.stockItemName}>{input('stockItemName', 'text', { maxLength: 100 })}</Field>
          <Field label="Supplier" required error={errors.supplierId}>{select('supplierId', l?.suppliers, 'Select supplier…')}</Field>
          <Field label="Brand" error={errors.brand}>{input('brand', 'text', { maxLength: 50 })}</Field>
          <Field label="Color" error={errors.colorId}>{select('colorId', l?.colors, '(none)')}</Field>
          <Field label="Unit package" required error={errors.unitPackageId}>{select('unitPackageId', l?.packageTypes, 'Select package…')}</Field>
          <Field label="Outer package" required error={errors.outerPackageId}>{select('outerPackageId', l?.packageTypes, 'Select package…')}</Field>
          <Field label="Size" error={errors.size}>{input('size', 'text', { maxLength: 20 })}</Field>
          <Field label="Barcode" error={errors.barcode}>{input('barcode', 'text', { maxLength: 50 })}</Field>
        </div>

        <h3>Pricing</h3>
        <div className="form-grid">
          <Field label="Unit price (USD)" required error={errors.unitPrice}>{input('unitPrice', 'number', { min: 0, step: '0.01' })}</Field>
          <Field label="Recommended retail price" error={errors.recommendedRetailPrice}>{input('recommendedRetailPrice', 'number', { min: 0, step: '0.01' })}</Field>
          <Field label="Tax rate %" required error={errors.taxRate}>{input('taxRate', 'number', { min: 0, max: 100, step: '0.001' })}</Field>
        </div>

        <h3>Stock</h3>
        <div className="form-grid">
          <Field label="Quantity on hand" required error={errors.quantityOnHand}>{input('quantityOnHand', 'number', { min: 0 })}</Field>
          <Field label="Reorder level" required error={errors.reorderLevel} hint="Below this, the item shows on Stock reorder.">{input('reorderLevel', 'number', { min: 0 })}</Field>
          <Field label="Target stock level" required error={errors.targetStockLevel} hint="Reorders top stock up to this.">{input('targetStockLevel', 'number', { min: 0 })}</Field>
          <Field label="Bin location" error={errors.binLocation}>{input('binLocation', 'text', { maxLength: 20 })}</Field>
          <Field label="Lead time (days)" required error={errors.leadTimeDays}>{input('leadTimeDays', 'number', { min: 0, max: 365 })}</Field>
          <Field label="Quantity per outer" required error={errors.quantityPerOuter}>{input('quantityPerOuter', 'number', { min: 1 })}</Field>
          <Field label="Typical weight per unit (kg)" required error={errors.typicalWeightPerUnit}>{input('typicalWeightPerUnit', 'number', { min: 0, step: '0.001' })}</Field>
          <div className="field">
            <span className="label">Chiller stock</span>
            <label className="check">
              <input type="checkbox" checked={chiller} onChange={(e) => setChiller(e.target.checked)} />
              Keep refrigerated
            </label>
          </div>
        </div>

        {message && <p className="err" role="alert">{message}</p>}
        <div className="row-actions end">
          <Link className="btn secondary" to="/manual/items">Cancel</Link>
          <button type="submit" className="btn" disabled={saving || (!isNew && !existing.data)}>
            {saving ? 'Saving…' : isNew ? 'Save' : 'Save changes'}
          </button>
        </div>
      </form>
    </>
  )
}
