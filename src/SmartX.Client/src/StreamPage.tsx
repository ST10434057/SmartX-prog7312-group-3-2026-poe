import { useCallback, useEffect, useMemo, useState, type ReactNode } from 'react'
import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import { api, json, BASE, formatTime, formatValue, deviceValue, type Reading, type Snapshot } from './streamApi'
import './streamStyles.css'

type ActionRunner = (fn: () => Promise<unknown>, message: string) => Promise<void>
function Pill({ children, tone = 'muted' }: { children: ReactNode; tone?: 'critical' | 'warning' | 'healthy' | 'muted' | 'info' }) {
  return <span className={`pill pill-${tone.toLowerCase()}`}>{children}</span>;
}
function Stat({ name, value, sub, icon }: { name: string; value: string | number; sub: string; icon: string }) {
  return <div className="stat"><div className="stat-head"><span>{name}</span><span className="stat-icon">{icon}</span></div><div className="stat-number">{value}</div><div className="stat-sub">{sub}</div></div>;
}
function Sparkline({ readings, label }: { readings: Reading[]; label?: string }) {
  const numeric = readings.filter(r => r.numberValue !== null);
  if (numeric.length < 2) return <div className="empty-chart">Waiting for numeric telemetry…</div>;
  const data = numeric.slice(-80);
  const numbers = data.map(r => r.numberValue!);
  const lower = Math.min(...numbers) - 1;
  const upper = Math.max(...numbers) + 1;
  const y = (v: number) => 100 - ((v - lower) / Math.max(1, upper - lower)) * 87 - 5;
  const points = numbers.map((n, i) => `${(i / Math.max(1, numbers.length - 1)) * 600},${y(n)}`).join(' ');
  return <div className="chart-wrap"><svg className="chart" viewBox="0 0 600 110" preserveAspectRatio="none" role="img" aria-label={label || 'Time series telemetry plot'}>
    <defs><linearGradient id="graphfill" x1="0" x2="0" y1="0" y2="1"><stop offset="0%" stopColor="#36d3c5" stopOpacity=".22"/><stop offset="100%" stopColor="#36d3c5" stopOpacity="0"/></linearGradient></defs>
    {[25, 55, 85].map(v => <line key={v} x1="0" x2="600" y1={v} y2={v} stroke="currentColor" opacity=".12" strokeDasharray="5 7" />)}
    <polygon points={`0,110 ${points} 600,110`} fill="url(#graphfill)" />
    <polyline points={points} fill="none" stroke="#28bfb3" strokeWidth="2.9" strokeLinejoin="round" strokeLinecap="round" vectorEffect="non-scaling-stroke" />
    {data.filter(r => r.severity === 'Critical').map(r => {
      const i = data.indexOf(r);
      return <circle key={r.id} cx={(i / Math.max(1, data.length - 1)) * 600} cy={y(r.numberValue!)} r="5" fill="#ff647d" stroke="#fff" strokeWidth="1.5" />;
    })}
  </svg><div className="chart-axis"><span>{formatTime(data[0]?.recordedAt)}</span><span>LIVE HISTORY · {data.length} SAMPLES</span><span>{formatTime(data[data.length - 1]?.recordedAt)}</span></div></div>;
}

function exportReadingsCsv(deviceName: string, rows: Reading[]): void {
  if (!rows.length) return
  // Escape CSV cells and neutralise spreadsheet formula injection in user-supplied strings.
  const cell = (value: string | number | null): string => {
    if (value === null) return ''
    const str = String(value)
    const safe = typeof value === 'string' && /^[\s]*[=+@-]/.test(str) ? `'${str}` : str
    return `"${safe.replaceAll('"', '""')}"`
  }
  const header = ['Recorded at (UTC)', 'Device ID', 'Type', 'Numeric value', 'Boolean value', 'Unit', 'Severity', 'Queue lane', 'Source']
  const content = [header.map(cell).join(','), ...rows.map(r =>
    [r.recordedAt, r.deviceId, r.valueType, r.numberValue, r.booleanValue === null ? '' : String(r.booleanValue),
      r.unit, r.severity, r.queueLane, r.source].map(cell).join(','))].join('\r\n')
  const url = URL.createObjectURL(new Blob(['\uFEFF' + content], { type: 'text/csv;charset=utf-8' }))
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = `SmartX_${deviceName.replace(/[^a-z0-9-_]+/gi, '_').slice(0, 45)}_telemetry.csv`
  document.body.appendChild(anchor)
  anchor.click()
  anchor.remove()
  setTimeout(() => URL.revokeObjectURL(url), 1000)
}

function Stream({ snap, run }: { snap: Snapshot | null; run: ActionRunner }) {
  const [search, setSearch] = useState('');
  const [category, setCategory] = useState('All');
  const [alertOnly, setAlertOnly] = useState(false);
  const [selectedId, setSelectedId] = useState('');
  const [tab, setTab] = useState<'telemetry'|'commands'>('telemetry');
  const [history, setHistory] = useState<Reading[]>([]);
  const [historyLimit, setHistoryLimit] = useState(60);
  const devices = useMemo(() => (snap?.devices ?? []).filter(d => {
    const match = `${d.id} ${d.mac} ${d.name} ${d.metric} ${d.location}`.toLowerCase().includes(search.toLowerCase());
    return match && (category === 'All' || d.category === category) && (!alertOnly || snap?.alerts.some(a => a.deviceId === d.id));
  }), [snap, search, category, alertOnly]);
  const selected = snap?.devices.find(d => d.id === selectedId);
  useEffect(() => {
    if (!selectedId && snap?.devices.length) setSelectedId(snap.devices[0].id)
  }, [selectedId, snap?.devices]);
  useEffect(() => {
    const q = search.trim(); if (q.length < 2) return;
    const t = setTimeout(() => { void api('/api/stream/searches', json('POST', { query: q })).catch(() => undefined); }, 650);
    return () => clearTimeout(t);
  }, [search]);
  useEffect(() => {
    let alive = true;
    const load = async () => { try {
      const rows = await api<Reading[]>(`/api/stream/history/${encodeURIComponent(selectedId)}?limit=${historyLimit}`);
      if (alive) setHistory(rows);
    } catch { /* already shown in connection status */ } };
    void load(); const timer = setInterval(() => void load(), 1800);
    return () => { alive = false; clearInterval(timer); };
  }, [selectedId, historyLimit]);
  const command = (deviceId: string, mode: string) =>
    void run(() => api('/api/stream/commands', json('POST', { deviceId, mode })), `Manual ${mode} override issued`);
  const criticalDevice = snap?.devices.find(d => d.category === 'Environmental' && d.metric.toLowerCase().includes('moisture'))
    ?? snap?.devices.find(d => d.category === 'Environmental')
  const simulateCritical = () => {
    if (criticalDevice) void run(() => api(`/api/stream/simulation/critical/${encodeURIComponent(criticalDevice.id)}`, json('POST')),
      'Critical telemetry injected — inspect priority processing and incident journal')
  }
  const simulateDisconnect = () => {
    if (selected) void run(() => api(`/api/stream/simulation/disconnect/${encodeURIComponent(selected.id)}`, json('POST')),
      `${selected.name}: simulated disconnect recorded`)
  }
  const simulateReconnect = () => {
    if (selected) void run(() => api(`/api/stream/simulation/heartbeat/${encodeURIComponent(selected.id)}`, json('POST')),
      `${selected.name}: simulated heartbeat restored`)
  }

  return <>
    <div className="grid4"><Stat name="Packets accepted" value={snap?.queues.accepted ?? '—'} sub="HTTP ingress / typed packets" icon="↧"/><Stat name="Priority processed" value={snap?.queues.priorityProcessed ?? '—'} sub="Critical events bypass FIFO" icon="⚡"/><Stat name="Queued packets" value={(snap?.queues.fifoDepth ?? 0) + (snap?.queues.priorityDepth ?? 0)} sub={`FIFO ${snap?.queues.fifoDepth ?? 0} · PRIORITY ${snap?.queues.priorityDepth ?? 0}`} icon="≋"/><Stat name="Active alerts" value={snap?.alerts.length ?? '—'} sub={`${snap?.searchCount ?? 0} operator searches recorded`} icon="⚑"/></div>
    <section className="panel operations-lab" aria-label="Operations demonstration toolkit">
      <div className="panel-title in-panel"><div><h3>Operations lab</h3><p className="panel-description">Repeatable scenarios using the real API, queues and incident log</p></div><span>PART 2 EVIDENCE</span></div>
      <div className="lab-layout"><div className="lab-instructions"><strong>Three-step live demonstration</strong><p><b>1.</b> Inject critical moisture telemetry. <b>2.</b> Simulate a node disconnect. <b>3.</b> Restore its heartbeat. Opened and resolved incidents remain in the journal below.</p><small>Simulation tools are for local testing only. They do not control physical hardware.</small></div>
        <div className="lab-buttons"><button className="btn lab-critical" disabled={!criticalDevice} onClick={simulateCritical}>⚡ Critical moisture</button><button className="btn outline" disabled={!selected} onClick={simulateDisconnect}>⛔ Disconnect selected</button><button className="btn outline" disabled={!selected} onClick={simulateReconnect}>✓ Restore heartbeat</button></div></div>
      <div className="lab-evidence"><span><strong>{snap?.queues.priorityProcessed ?? 0}</strong> priority packets</span><span><strong>{snap?.incidentJournal.length ?? 0}</strong> recent transitions</span><span><strong>{snap?.duplicateAlertsSuppressed ?? 0}</strong> duplicate warnings suppressed</span><span><strong>{snap?.undoDepth ?? 0}</strong> undo entries</span></div>
    </section>
    <div className="stream-top"><section className="panel search-panel"><div className="panel-title in-panel"><h3>Device explorer</h3><span>{devices.length} MATCHING</span></div><div className="filter-row"><input aria-label="Search device name, ID, MAC or zone" className="search-input" placeholder="⌕  Search device, ID, MAC, zone…" value={search} onChange={e => setSearch(e.target.value)}/><select aria-label="Filter by category" value={category} onChange={e => setCategory(e.target.value)}><option>All</option><option>Environmental</option><option>Power Consumption</option><option>Actuator</option></select><label className="checkbox"><input type="checkbox" checked={alertOnly} onChange={e => setAlertOnly(e.target.checked)}/> Alerts only</label></div>
      <div className="device-list">{devices.map(d => <button key={d.id} className={d.id === selectedId ? 'device-row selected' : 'device-row'} onClick={() => setSelectedId(d.id)}><span className={`device-icon ${d.category === 'Environmental' ? 'environmental' : d.category === 'Actuator' ? 'actuator' : 'power'}`}>{d.category === 'Environmental' ? '◌' : d.category === 'Actuator' ? '⚙' : 'ϟ'}</span><span className="device-name"><strong>{d.name}</strong><small>{d.id} · {d.location}</small></span><span className="device-last"><strong>{deviceValue(d)}</strong><Pill tone={d.health === 'Critical' || d.health === 'Offline' ? 'critical' : d.health === 'Warning' ? 'warning' : 'healthy'}>{d.health}</Pill></span></button>)}{!devices.length && <div className="empty-state">No matching devices. Try a broader filter.</div>}</div>
      </section><section className="panel detail-panel"><div className="panel-title in-panel"><h3>Selected node · live signal</h3>{selected && <Pill tone={selected.online ? 'healthy' : 'critical'}>{selected.online ? 'ONLINE' : 'OFFLINE'}</Pill>}</div>
        {selected ? <><div className="signal-header"><div><span className="small-label">{selected.id} · {selected.metric.toUpperCase()}</span><h2>{deviceValue(selected)}</h2><span className="signal-meta">{selected.name} · {selected.location}</span></div><div className="right-meta">LAST PACKET<br/><strong>{formatTime(selected.lastSeen)}</strong></div></div><div className="history-toolbar"><label htmlFor="history-limit">Timestamp-sorted readings</label><div><select id="history-limit" value={historyLimit} onChange={e => setHistoryLimit(Number(e.target.value))}><option value={20}>Last 20</option><option value={60}>Last 60</option><option value={120}>Last 120</option></select><button className="btn outline btn-small" disabled={!history.length} onClick={() => exportReadingsCsv(selected.name, history)}>↓ Export CSV</button></div></div><Sparkline readings={history} label={`${selected.name} time-series`}/><div className="signal-summary"><span>MAC <strong>{selected.mac}</strong></span><span>THRESHOLD <strong>{selected.min ?? '—'} – {selected.max ?? '—'} {selected.unit}</strong></span></div>
          <div className="command-panel"><div className="command-heading"><h4>Manual device override</h4><Pill tone={selected.overrideMode === 'AUTO' ? 'healthy' : 'warning'}>{selected.overrideMode}</Pill></div>{selected.category !== 'Actuator' ? <p className="muted">This is a read-only monitoring node. Select a controllable pump, valve or relay to issue ON/OFF/AUTO overrides.</p> : <div className="command-actions"><button className="btn cmd-on" disabled={selected.overrideMode === 'ON'} onClick={() => command(selected.id, 'ON')}>▶ ON</button><button className="btn cmd-off" disabled={selected.overrideMode === 'OFF'} onClick={() => command(selected.id, 'OFF')}>■ OFF</button><button className="btn outline" disabled={selected.overrideMode === 'AUTO'} onClick={() => command(selected.id, 'AUTO')}>⟳ AUTO</button></div>}</div>
        </> : <div className="empty-state">Choose a node from the device explorer.</div>}
      </section></div>
    <div className="stream-bottom"><section className="panel"><div className="panel-title in-panel"><div><h3>Suggested actions</h3><p className="panel-description">Explainable, evidence-based operational insights</p></div><span>AUTOMATED ENGINE</span></div><div className="insight-list">{snap?.insights.map(s => <div key={s.id} className={`insight insight-${s.severity.toLowerCase().replace(/ /g,'-')}`}><span className="insight-dot">{s.severity === 'Critical' ? '!' : '✧'}</span><div className="insight-body"><div className="insight-head"><strong>{s.heading}</strong><Pill tone={s.severity === 'Critical' ? 'critical' : s.severity === 'Warning' ? 'warning' : 'info'}>{s.severity}</Pill></div><p>{s.explanation}</p><small>{s.basis}{s.evidenceCount > 1 ? ` · ${s.evidenceCount} observations` : ''}</small>{s.deviceId && <div className="insight-actions"><button className="link-button" onClick={() => setSelectedId(s.deviceId)}>Inspect {s.deviceName} ↗</button>{s.suggestedMode && <button className="btn outline btn-small" onClick={() => command(s.deviceId, s.suggestedMode)}>Review &amp; issue {s.suggestedMode}</button>}</div>}</div></div>)}</div></section>
    <section className="panel"><div className="panel-title in-panel"><div><h3>Active incidents</h3><p className="panel-description">Unique node alerts · no duplicate warnings</p></div><Pill tone={snap?.alerts.length ? 'critical' : 'healthy'}>{snap?.alerts.length ?? 0} OPEN</Pill></div>
      <div className="incident-list">{snap?.alerts.slice(0, 9).map(a => <button key={a.key} className="incident" onClick={() => setSelectedId(a.deviceId)}><span className="incident-symbol">!</span><span><strong>{a.deviceName}</strong><small>{a.message}</small><time>{formatTime(a.since)}</time></span></button>)}{!snap?.alerts.length && <div className="incident-healthy"><span>✓</span><strong>No active anomalies</strong><p>The gateway is monitoring device thresholds and heartbeats.</p></div>}</div>
      <div className="scenario-box"><strong>Why are incidents unique?</strong><p>Active incidents come from HashSet keys. Repeated warnings increment the suppression counter, while open and resolved transitions remain in the incident journal.</p></div>
    </section></div>
    <section className="panel journal-panel" aria-label="Incident transition journal"><div className="panel-title in-panel"><div><h3>Incident lifecycle journal</h3><p className="panel-description">Persistent session evidence · chronological transitions · HashSet deduplication</p></div><Pill tone="info">LAST {snap?.incidentJournal.length ?? 0}</Pill></div>
      <div className="journal-scroll"><table><thead><tr><th>UTC / LOCAL DISPLAY</th><th>SENSOR</th><th>SEVERITY</th><th>TRANSITION</th><th>EVENT DETAILS</th></tr></thead><tbody>{snap?.incidentJournal.slice(0, 24).map(e => <tr key={e.id}><td>{formatTime(e.at)}</td><td><button className="journal-link" onClick={() => setSelectedId(e.deviceId)}>{e.deviceName}</button></td><td><Pill tone={e.severity === 'Critical' ? 'critical' : e.severity === 'Warning' ? 'warning' : 'info'}>{e.severity}</Pill></td><td><Pill tone={e.transition === 'OPENED' ? 'critical' : 'healthy'}>{e.transition}</Pill></td><td className="journal-details">{e.message}</td></tr>)}</tbody></table>{!snap?.incidentJournal.length && <div className="empty-state">No incident transitions yet. Use Operations lab above to simulate a critical reading or disconnect.</div>}</div>
    </section>
    <section className="panel log-panel"><div className="panel-title in-panel"><div><h3>Command history &amp; telemetry</h3><p className="panel-description">Chronologically ordered history and LIFO override rollback</p></div><div className="log-controls"><button className="btn outline" disabled={!snap?.undoDepth} onClick={() => void run(() => api('/api/stream/commands/undo', json('POST')), 'Last manual command reversed')}>↶ Undo last override ({snap?.undoDepth ?? 0})</button><div className="tab-group"><button className={tab === 'telemetry' ? 'tab active' : 'tab'} onClick={() => setTab('telemetry')}>Telemetry</button><button className={tab === 'commands' ? 'tab active' : 'tab'} onClick={() => setTab('commands')}>Commands</button></div></div></div>
      <div className="table-wrap"><table><thead><tr>{tab === 'telemetry' ? <><th>TIME</th><th>DEVICE</th><th>VALUE</th><th>PROCESSING LANE</th><th>STATUS</th></> : <><th>TIME</th><th>DEVICE</th><th>PREVIOUS</th><th>COMMAND</th><th>EVENT</th></>}</tr></thead><tbody>{tab === 'telemetry' ? snap?.recent.slice(0, 20).map(r => <tr key={r.id}><td>{formatTime(r.recordedAt)}</td><td>{r.deviceId}</td><td className="mono">{formatValue(r)}</td><td><Pill tone={r.queueLane === 'PRIORITY' ? 'critical' : 'muted'}>{r.queueLane}</Pill></td><td><Pill tone={r.severity === 'Critical' ? 'critical' : r.severity === 'Warning' ? 'warning' : 'healthy'}>{r.severity}</Pill></td></tr>) : snap?.commands.slice(0, 20).map(c => <tr key={c.id}><td>{formatTime(c.at)}</td><td>{c.deviceName}</td><td>{c.previousMode}</td><td><strong>{c.mode}</strong></td><td><Pill tone={c.isUndo ? 'warning' : 'info'}>{c.isUndo ? 'UNDO' : 'MANUAL'}</Pill></td></tr>)}</tbody></table>{!(tab === 'telemetry' ? snap?.recent.length : snap?.commands.length) && <div className="empty-state">No entries yet. Send a packet or issue a command.</div>}</div>
    </section>
  </>;
}

export function StreamPage() {
  const [snap, setSnap] = useState<Snapshot | null>(null)
  const [online, setOnline] = useState(false)
  const [freeze, setFreeze] = useState(false)
  const [notice, setNotice] = useState<{ message: string; error: boolean } | null>(null)
  const refresh = useCallback(async (force = false) => {
    if (freeze && !force) return
    try { const data = await api<Snapshot>('/api/stream/dashboard'); setSnap(data); setOnline(true) }
    catch { setOnline(false) }
  }, [freeze])
  useEffect(() => { void refresh(); const timer = setInterval(() => void refresh(), 1800); return () => clearInterval(timer) }, [refresh])
  useEffect(() => {
    const connection = new HubConnectionBuilder().withUrl(`${BASE}/hubs/telemetry`)
      .withAutomaticReconnect().configureLogging(LogLevel.Error).build()
    let timeout: ReturnType<typeof setTimeout> | null = null
    connection.on('telemetryProcessed', () => {
      if (timeout) return
      timeout = setTimeout(() => { timeout = null; void refresh() }, 350)
    })
    void connection.start().catch(() => undefined)
    return () => { if (timeout) clearTimeout(timeout); if (connection.state !== HubConnectionState.Disconnected) void connection.stop() }
  }, [refresh])
  const run: ActionRunner = useCallback(async (fn, message) => {
    try { await fn(); setNotice({ message, error: false }); await refresh(true) }
    catch (error) { setNotice({ message: error instanceof Error ? error.message : 'Request failed', error: true }) }
  }, [refresh])
  useEffect(() => { if (!notice) return; const timer = setTimeout(() => setNotice(null), 4500); return () => clearTimeout(timer) }, [notice])
  return <div className="smartx-stream">
    <div className="stream-intro"><div><span className="eyebrow">PILLAR 02 · REAL-TIME OPERATIONS</span><h1>Command Stream &amp; History</h1><p>One shared device registry · priority telemetry · reversible overrides · deterministic operational insights.</p></div><div className="stream-status-controls"><button className="btn outline btn-small" onClick={() => setFreeze(v => !v)}>{freeze ? '▶ Resume live view' : '⏸ Freeze display'}</button><span className={`stream-connection ${online ? 'stream-up' : 'stream-down'}`}>{freeze ? '◼ View frozen' : online ? '● API connected' : '○ API unavailable'}</span></div></div>
    {!online && !freeze && <p className="stream-alert">Start SmartX.Api on port 5088 to connect.</p>}
    {freeze && <p className="stream-frozen" role="status">Display frozen for inspection. API traffic continues; manual actions still refresh immediately. Click “Resume live view” to follow new events.</p>}
    <Stream snap={snap} run={run}/>
    {notice && <div className={`stream-toast ${notice.error ? 'stream-error' : ''}`} role="status"><span>{notice.error ? '⚠' : '✓'}</span>{notice.message}<button onClick={() => setNotice(null)} aria-label="Close alert">×</button></div>}
  </div>
}
