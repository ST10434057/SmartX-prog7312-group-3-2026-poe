import { FormEvent, useState } from 'react'
import { api } from '../api/client'
import type { SensorProfile } from '../types'

export function SensorRegistrationForm({ onCreated }: { onCreated: (sensor: SensorProfile) => void }) {
  const [form, setForm] = useState({ uniqueIdentifier: 'AA:BB:CC:DD:EE:01', displayName: 'Hydroponics Node A', location: 'Facility A / Zone 1 / Sub-Zone B', category: 1 })
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)
  async function submit(e: FormEvent) {
    e.preventDefault(); setBusy(true); setMessage('')
    try { const created = await api.registerSensor(form); onCreated(created); setMessage('Sensor registered successfully.') }
    catch (err) { setMessage(err instanceof Error ? err.message : 'Registration failed.') }
    finally { setBusy(false) }
  }
  return <form className="panel form-grid" onSubmit={submit}>
    <div className="panel-heading"><div><span className="eyebrow">Device profile</span><h2>Register sensor</h2></div><span className="status-pill">Validated API</span></div>
    <label>MAC address / unique identifier<input value={form.uniqueIdentifier} maxLength={64} onChange={e => setForm({ ...form, uniqueIdentifier: e.target.value })} required /></label>
    <label>Display name<input value={form.displayName} maxLength={80} onChange={e => setForm({ ...form, displayName: e.target.value })} required /></label>
    <label>Deployment location<input value={form.location} maxLength={120} onChange={e => setForm({ ...form, location: e.target.value })} required /></label>
    <label>Sensor category<select value={form.category} onChange={e => setForm({ ...form, category: Number(e.target.value) })}><option value={1}>Environmental</option><option value={2}>Power Consumption</option><option value={3}>Actuator</option></select></label>
    <button className="primary" disabled={busy}>{busy ? 'Registering…' : 'Register sensor'}</button>
    {message && <p className="form-message" role="status">{message}</p>}
  </form>
}
