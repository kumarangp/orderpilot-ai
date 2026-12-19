import { useEffect, useState, type FormEvent } from 'react'
import { Link, useNavigate, useParams } from 'react-router'
import { ApiError, postJson, putJson } from '../../api/client'
import { toNumber, toNumberOrNull } from '../../api/format'
import type { CityLookup, CustomerDetails, CustomerUpsert, MasterLookups } from '../../api/types'
import { Field } from '../../components/Field'
import { PageHead } from '../../components/PageHead'
import { SearchSelect, type Option } from '../../components/SearchSelect'
import { useApi } from '../../hooks/useApi'

// Inputs hold strings while the user types; they are converted to numbers only on save.
interface FormState {
  customerName: string
  customerCategoryId: string
  billToCustomerId: string
  contactName: string
  phoneNumber: string
  emailAddress: string
  deliveryMethodId: string
  city: Option | null
  addressLine1: string
  addressLine2: string
  postalCode: string
  creditLimit: string
  paymentDays: string
  isOnCreditHold: boolean
  websiteUrl: string
}

const EMPTY: FormState = {
  customerName: '', customerCategoryId: '', billToCustomerId: '', contactName: '', phoneNumber: '', emailAddress: '',
  deliveryMethodId: '', city: null, addressLine1: '', addressLine2: '', postalCode: '', creditLimit: '',
  paymentDays: '7', isOnCreditHold: false, websiteUrl: '',
}

const fromDetails = (d: CustomerDetails): FormState => ({
  customerName: d.customerName,
  customerCategoryId: String(d.customerCategoryId),
  billToCustomerId: d.billToCustomerId == null ? '' : String(d.billToCustomerId),
  contactName: d.contactName,
  phoneNumber: d.phoneNumber,
  emailAddress: d.emailAddress ?? '',
  deliveryMethodId: String(d.deliveryMethodId),
  city: { id: d.deliveryCityId, label: d.deliveryCityName },
  addressLine1: d.addressLine1,
  addressLine2: d.addressLine2 ?? '',
  postalCode: d.postalCode,
  creditLimit: d.creditLimit == null ? '' : String(d.creditLimit),
  paymentDays: String(d.paymentDays),
  isOnCreditHold: d.isOnCreditHold,
  websiteUrl: d.websiteUrl ?? '',
})

const toRequest = (f: FormState): CustomerUpsert => ({
  customerName: f.customerName,
  customerCategoryId: toNumber(f.customerCategoryId),
  billToCustomerId: toNumberOrNull(f.billToCustomerId),
  contactName: f.contactName,
  phoneNumber: f.phoneNumber,
  emailAddress: f.emailAddress.trim() || null,
  deliveryMethodId: toNumber(f.deliveryMethodId),
  deliveryCityId: f.city?.id ?? 0,
  addressLine1: f.addressLine1,
  addressLine2: f.addressLine2.trim() || null,
  postalCode: f.postalCode,
  creditLimit: toNumberOrNull(f.creditLimit),
  paymentDays: toNumber(f.paymentDays),
  isOnCreditHold: f.isOnCreditHold,
  websiteUrl: f.websiteUrl.trim() || null,
})

// Master > Customers > New / Edit. One component for both: the :id route parameter decides.
export default function CustomerFormPage() {
  const { id } = useParams()
  const isNew = id === undefined
  const navigate = useNavigate()
  const lookups = useApi<MasterLookups>('/master/lookups')
  const existing = useApi<CustomerDetails>(isNew ? null : `/master/customers/${id}`)

  const [form, setForm] = useState<FormState>(EMPTY)
  const [errors, setErrors] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<string | null>(null)
  const [saving, setSaving] = useState(false)

  useEffect(() => { if (existing.data) setForm(fromDetails(existing.data)) }, [existing.data])

  // One setter for every text input: set('phoneNumber') returns that input's onChange handler.
  const set = (key: keyof FormState) => (e: { target: { value: string } }) => {
    setForm((f) => ({ ...f, [key]: e.target.value }))
    setErrors((er) => ({ ...er, [key]: '' }))
  }

  const save = async (e: FormEvent) => {
    e.preventDefault()
    setSaving(true); setMessage(null)
    try {
      const body = toRequest(form)
      if (isNew) {
        const created = await postJson<{ id: number }>('/master/customers', body)
        navigate('/manual/customers', { state: { flash: `Customer #${created.id} created: ${body.customerName.trim()}` } })
      } else {
        await putJson(`/master/customers/${id}`, body)
        navigate('/manual/customers', { state: { flash: `Customer #${id} updated: ${body.customerName.trim()}` } })
      }
    } catch (err) {
      if (err instanceof ApiError && Object.keys(err.fieldErrors).length > 0) {
        // the server's per-field messages; the city picker sends deliveryCityId
        setErrors({ ...err.fieldErrors, city: err.fieldErrors.deliveryCityId ?? '' })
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
  const headOffices = (l?.headOffices ?? []).filter((h) => String(h.id) !== id)

  return (
    <>
      <PageHead group="Master" title={isNew ? 'New customer' : `Edit customer #${id}`} sub="Fields marked * are required." />
      <form className="panel form" onSubmit={(e) => void save(e)} noValidate>
        <h3>Account</h3>
        <div className="form-grid">
          <Field label="Customer name" required error={errors.customerName}>
            <input className="input" value={form.customerName} onChange={set('customerName')} maxLength={100} />
          </Field>
          <Field label="Category" required error={errors.customerCategoryId}>
            <select className="input" value={form.customerCategoryId} onChange={set('customerCategoryId')}>
              <option value="">Select category…</option>
              {l?.customerCategories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
            </select>
          </Field>
          <Field label="Bill to (head office)" error={errors.billToCustomerId} hint="Branches are invoiced through their head office.">
            <select className="input" value={form.billToCustomerId} onChange={set('billToCustomerId')}>
              <option value="">Itself (this is a head office)</option>
              {headOffices.map((h) => <option key={h.id} value={h.id}>{h.name}</option>)}
            </select>
          </Field>
        </div>

        <h3>Primary contact</h3>
        <div className="form-grid">
          <Field label="Contact name" required error={errors.contactName}>
            <input className="input" value={form.contactName} onChange={set('contactName')} maxLength={50} />
          </Field>
          <Field label="Phone" required error={errors.phoneNumber}>
            <input className="input" type="tel" placeholder="(308) 555-0100" value={form.phoneNumber} onChange={set('phoneNumber')} maxLength={20} />
          </Field>
          <Field label="Email" error={errors.emailAddress}>
            <input className="input" type="email" value={form.emailAddress} onChange={set('emailAddress')} maxLength={256} />
          </Field>
        </div>

        <h3>Delivery</h3>
        <div className="form-grid">
          <Field label="Delivery method" required error={errors.deliveryMethodId}>
            <select className="input" value={form.deliveryMethodId} onChange={set('deliveryMethodId')}>
              <option value="">Select method…</option>
              {l?.deliveryMethods.map((m) => <option key={m.id} value={m.id}>{m.name}</option>)}
            </select>
          </Field>
          <SearchSelect<CityLookup>
            label="City" required placeholder="Type 2+ letters, e.g. Lisco"
            value={form.city}
            onChange={(city) => { setForm((f) => ({ ...f, city })); setErrors((er) => ({ ...er, city: '' })) }}
            path={(t) => `/master/cities?name=${encodeURIComponent(t)}`}
            toOption={(c) => ({ id: c.cityId, label: c.name })}
            error={errors.city}
          />
          <Field label="Postal code" required error={errors.postalCode}>
            <input className="input" value={form.postalCode} onChange={set('postalCode')} maxLength={10} />
          </Field>
          <Field label="Address line 1" required error={errors.addressLine1}>
            <input className="input" value={form.addressLine1} onChange={set('addressLine1')} maxLength={60} />
          </Field>
          <Field label="Address line 2" error={errors.addressLine2}>
            <input className="input" value={form.addressLine2} onChange={set('addressLine2')} maxLength={60} />
          </Field>
          <Field label="Website" error={errors.websiteUrl}>
            <input className="input" type="url" placeholder="https://" value={form.websiteUrl} onChange={set('websiteUrl')} maxLength={256} />
          </Field>
        </div>

        <h3>Credit</h3>
        <div className="form-grid">
          <Field label="Credit limit (USD)" error={errors.creditLimit} hint="Empty = no limit (billed to head office).">
            <input className="input" type="number" min={0} step="0.01" value={form.creditLimit} onChange={set('creditLimit')} />
          </Field>
          <Field label="Payment days" required error={errors.paymentDays}>
            <input className="input" type="number" min={0} max={90} value={form.paymentDays} onChange={set('paymentDays')} />
          </Field>
          <div className="field">
            <span className="label">Credit hold</span>
            <label className="check">
              <input type="checkbox" checked={form.isOnCreditHold}
                onChange={(e) => setForm((f) => ({ ...f, isOnCreditHold: e.target.checked }))} />
              Stop new orders for this customer
            </label>
          </div>
        </div>

        {message && <p className="err" role="alert">{message}</p>}
        <div className="row-actions end">
          <Link className="btn secondary" to="/manual/customers">Cancel</Link>
          <button type="submit" className="btn" disabled={saving || (!isNew && !existing.data)}>
            {saving ? 'Saving…' : isNew ? 'Save' : 'Save changes'}
          </button>
        </div>
      </form>
    </>
  )
}
