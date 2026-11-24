import { useEffect, useState } from 'react'
import { api } from '../api/client'
import type { AnomalyRecord, TelemetryView } from '../types'

const labels = { 1: 'Info', 2: 'Warning', 3: 'Critical' }

function valueLabel(item: TelemetryView) {
  const value = item.numericValue ?? item.booleanValue
  return `${String(value)} ${item.unit}`.trim()
}

export function AnomalySpotlight({ anomalies, onAcknowledged }: { anomalies: AnomalyRecord[]; onAcknowledged: () => void }) {
  const active = anomalies.filter(x => !x.acknowledged)
  const [selected, setSelected] = useState<AnomalyRecord | null>(null)
  const [context, setContext] = useState<TelemetryView[]>([])
  const [contextError, setContextError] = useState('')
  const [busy, setBusy] = useState(false)

  useEffect(() => {
    setSelected(current => {
      if (!current) return active[0] ?? anomalies[0] ?? null
      return anomalies.find(x => x.id === current.id) ?? active[0] ?? anomalies[0] ?? null
    })
  }, [anomalies])

  useEffect(() => {
    let cancelled = false
    setContext([])
    setContextError('')
    if (!selected) return () => { cancelled = true }

    const metric = selected.metric === 'connectivity' ? undefined : selected.metric
    api.deviceTelemetry(selected.deviceId, metric, 12)
      .then(items => { if (!cancelled) setContext(items) })
      .catch(error => { if (!cancelled) setContextError(error instanceof Error ? error.message : 'Could not load diagnostic context.') })

    return () => { cancelled = true }
  }, [selected?.id, selected?.metric])

  async function acknowledge(item: AnomalyRecord) {
    setBusy(true)
    try {
      await api.acknowledge(item.id)
      await onAcknowledged()
    } finally {
      setBusy(false)
    }
  }

  return <section className="panel anomaly-panel">
    <div className="panel-heading"><div><span className="eyebrow">Chosen engagement strategy</span><h2>Live Anomaly Spotlight</h2></div><span className={`live-dot ${active.some(x => x.severity === 3) ? 'danger' : ''}`}>{active.length} active</span></div>
    <p className="muted">High-salience alerts surface abnormal spikes and disconnects immediately. Selecting an alert opens a diagnostic drill-down with recent readings and a recommended next action.</p>
    <div className="anomaly-layout">
      <div className="anomaly-list">
        {anomalies.length === 0 && <div className="empty-mini">No anomalies yet. Try moisture &lt; 20, temperature &gt; 45°C or power &gt; 5000 W.</div>}
        {anomalies.map(item => <button key={item.id} className={`anomaly-item sev-${item.severity} ${item.acknowledged ? 'ack' : ''}`} onClick={() => setSelected(item)}>
          <span className="severity-badge">{labels[item.severity]}</span><strong>{item.summary}</strong><small>{item.deviceName} · {item.metric}</small><time>{new Date(item.timestamp).toLocaleTimeString()}</time>
        </button>)}
      </div>
      {selected && <aside className="diagnostic-card">
        <span className="eyebrow">Diagnostic drill-down</span><h3>{selected.summary}</h3><p>{selected.detail}</p>
        <dl><div><dt>Device</dt><dd>{selected.deviceName}</dd></div><div><dt>Metric</dt><dd>{selected.metric}</dd></div><div><dt>Observed</dt><dd>{selected.numericValue ?? 'state event'}</dd></div></dl>
        <div className="context-box"><strong>Recent device context</strong>
          {contextError && <small>{contextError}</small>}
          {!contextError && context.length === 0 && <small>No earlier readings are available for this signal yet.</small>}
          {context.length > 0 && <div className="context-readings">{context.slice(0, 8).map((item, index) => <div key={`${item.timestamp}-${index}`}><span>{item.metric}</span><b>{valueLabel(item)}</b><time>{new Date(item.timestamp).toLocaleTimeString()}</time></div>)}</div>}
        </div>
        <div className="action-box"><strong>Recommended action</strong><p>{selected.recommendedAction}</p></div>
        {!selected.acknowledged && <button className="secondary" disabled={busy} onClick={() => acknowledge(selected)}>{busy ? 'Acknowledging…' : 'Acknowledge alert'}</button>}
      </aside>}
    </div>
  </section>
}
