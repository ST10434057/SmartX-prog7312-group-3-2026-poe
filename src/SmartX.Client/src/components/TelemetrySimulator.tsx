import { FormEvent, useMemo, useState } from 'react'
import { api } from '../api/client'
import type { SensorProfile } from '../types'

export function TelemetrySimulator({ sensors, onIngested }: { sensors: SensorProfile[]; onIngested: () => void }) {
  const [deviceId, setDeviceId] = useState('')
  const [type, setType] = useState<'float'|'int'|'bool'>('float')
  const [metric, setMetric] = useState('soil_moisture')
  const [value, setValue] = useState('54.2')
  const [unit, setUnit] = useState('%')
  const [message, setMessage] = useState('')
  const selected = useMemo(() => deviceId || sensors[0]?.id || '', [deviceId, sensors])

  async function submit(e: FormEvent) {
    e.preventDefault(); setMessage('')
    if (!selected) { setMessage('Register a sensor first.'); return }
    const base = { deviceId: selected, metric, unit, timestamp: new Date().toISOString(), correlationId: `ui-${Date.now()}` }
    try {
      if (type === 'float') await api.ingestFloat({ ...base, value: Number.parseFloat(value) })
      else if (type === 'int') await api.ingestInt({ ...base, value: Number.parseInt(value, 10) })
      else await api.ingestBool({ ...base, value: value.toLowerCase() === 'true' })
      setMessage('Telemetry accepted by the .NET API.'); onIngested()
    } catch (err) { setMessage(err instanceof Error ? err.message : 'Ingestion failed.') }
  }

  function preset(next: 'moisture'|'temperature'|'power'|'valve') {
    if (next === 'moisture') { setType('float'); setMetric('soil_moisture'); setValue('54.2'); setUnit('%') }
    if (next === 'temperature') { setType('float'); setMetric('temperature'); setValue('24.5'); setUnit('°C') }
    if (next === 'power') { setType('int'); setMetric('power_wattage'); setValue('1250'); setUnit('W') }
    if (next === 'valve') { setType('bool'); setMetric('valve_state'); setValue('true'); setUnit('state') }
  }

  return <form className="panel form-grid" onSubmit={submit}>
    <div className="panel-heading"><div><span className="eyebrow">Typed ingestion</span><h2>Telemetry simulator</h2></div><span className="status-pill">TelemetryPacket&lt;T&gt;</span></div>
    <div className="preset-row"><button type="button" onClick={() => preset('moisture')}>Moisture</button><button type="button" onClick={() => preset('temperature')}>Temperature</button><button type="button" onClick={() => preset('power')}>Power</button><button type="button" onClick={() => preset('valve')}>Valve</button></div>
    <label>Sensor<select value={selected} onChange={e => setDeviceId(e.target.value)}>{sensors.length === 0 && <option value="">No sensors registered</option>}{sensors.map(s => <option key={s.id} value={s.id}>{s.displayName} · {s.location}</option>)}</select></label>
    <label>Payload type<select value={type} onChange={e => setType(e.target.value as typeof type)}><option value="float">float</option><option value="int">int</option><option value="bool">bool</option></select></label>
    <label>Metric<input value={metric} onChange={e => setMetric(e.target.value)} required /></label>
    <label>Value<input value={value} onChange={e => setValue(e.target.value)} required /></label>
    <label>Unit<input value={unit} onChange={e => setUnit(e.target.value)} required /></label>
    <button className="primary">Push telemetry</button>
    {message && <p className="form-message" role="status">{message}</p>}
  </form>
}
