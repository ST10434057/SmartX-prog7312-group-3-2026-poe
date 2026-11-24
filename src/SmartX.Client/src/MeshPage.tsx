import { useCallback, useEffect, useMemo, useState } from 'react'
import { formatTime, formatValue, type Reading } from './streamApi'
import { meshApi, type AlgorithmEvidence, type MeshHistory, type MeshLink, type MeshNode, type MeshRoute, type MeshSnapshot } from './meshApi'
import './meshStyles.css'

function label(node: MeshNode): string {
  return node.isGateway ? 'Gateway' : node.name.length > 25 ? `${node.name.slice(0, 23)}…` : node.name
}
function shortId(id: string) { return id === 'gateway' ? 'gateway' : id.slice(0, 8) }
function moment(d: string | null | undefined) { return d ? formatTime(d) : 'Not reported' }
function prettyReading(reading: Reading): string { return formatValue(reading) }
function pathPoints(data: Reading[]): string {
  const values = [...data].reverse().filter(r => r.numberValue != null).slice(-65)
  if (values.length < 2) return ''
  const numbers = values.map(r => r.numberValue ?? 0)
  const min = Math.min(...numbers); const max = Math.max(...numbers)
  const range = max - min || 1
  return values.map((r, i) => `${(i / (values.length - 1) * 900).toFixed(1)},${(135 - ((r.numberValue! - min) / range) * 113).toFixed(1)}`).join(' ')
}

export function MeshPage() {
  const [snapshot, setSnapshot] = useState<MeshSnapshot | null>(null)
  const [selectedId, setSelectedId] = useState('')
  const [routing, setRouting] = useState<'shortest' | 'mst'>('shortest')
  const [route, setRoute] = useState<MeshRoute | null>(null)
  const [history, setHistory] = useState<MeshHistory | null>(null)
  const [evidence, setEvidence] = useState<AlgorithmEvidence | null>(null)
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [limit, setLimit] = useState(80)
  const [search, setSearch] = useState('')
  const [showMst, setShowMst] = useState(false)
  const [error, setError] = useState('')
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)
  const [linkFrom, setLinkFrom] = useState('gateway')
  const [linkTo, setLinkTo] = useState('')
  const [weight, setWeight] = useState('4.5')

  const refresh = useCallback(async () => {
    try {
      const data = await meshApi.overview()
      setSnapshot(data)
      setSelectedId(prev => data.nodes.some(n => n.id === prev && !n.isGateway) ? prev : data.nodes.find(n => !n.isGateway)?.id ?? '')
      setError('')
    } catch (ex) { setError(ex instanceof Error ? ex.message : 'Mesh API unavailable') }
  }, [])

  useEffect(() => {
    void refresh()
    const timer = window.setInterval(() => void refresh(), 3500)
    return () => window.clearInterval(timer)
  }, [refresh])
  useEffect(() => { void meshApi.evidence().then(setEvidence).catch(() => {}) }, [snapshot?.generatedAt])
  useEffect(() => {
    if (!selectedId) return
    let live = true
    void meshApi.route(selectedId, routing).then(r => { if (live) setRoute(r) }).catch(() => { if (live) setRoute(null) })
    return () => { live = false }
  }, [selectedId, routing, snapshot?.generatedAt])

  const loadHistory = useCallback(async () => {
    if (!selectedId) return
    try { setHistory(await meshApi.history(selectedId, from, to, limit)); setError('') }
    catch (ex) { setError(ex instanceof Error ? ex.message : 'History query failed') }
  }, [selectedId, from, to, limit])
  useEffect(() => {
    if (!selectedId) return
    let alive = true
    void meshApi.history(selectedId, '', '', 80).then(rows => { if (alive) setHistory(rows) }).catch(() => { if (alive) setHistory(null) })
    return () => { alive = false }
  }, [selectedId])

  const selected = snapshot?.nodes.find(n => n.id === selectedId)
  const lookup = useMemo(() => new Map(snapshot?.nodes.map(n => [n.id, n]) ?? []), [snapshot])
  const routedNodes = new Set(route?.found ? route.nodeIds : [])
  const routedLinks = new Set(route?.found ? route.linkIds : [])
  const mstLinks = new Set(snapshot?.mstLinks.map(x => x.id) ?? [])
  const filtered = snapshot?.nodes.filter(n => !n.isGateway &&
    [n.name, n.mac, n.id, n.location].some(item => item.toLowerCase().includes(search.toLowerCase()))) ?? []

  async function perform(action: () => Promise<unknown>, success: string) {
    setBusy(true); setError(''); setMessage('')
    try { await action(); setMessage(success); await refresh(); setEvidence(await meshApi.evidence()) }
    catch (ex) { setError(ex instanceof Error ? ex.message : 'Action failed') }
    finally { setBusy(false) }
  }

  function edgeStyle(edge: MeshLink): { stroke: string; strokeWidth: number; opacity: number; strokeDasharray?: string } {
    const a = lookup.get(edge.from), b = lookup.get(edge.to)
    const inactive = !a?.online || !b?.online
    if (inactive) return { stroke: '#c2cad2', strokeWidth: 2, opacity: .24, strokeDasharray: '6 8' }
    if (routedLinks.has(edge.id)) return { stroke: '#06b8bd', strokeWidth: 6, opacity: 1 }
    if (showMst && mstLinks.has(edge.id)) return { stroke: '#a57def', strokeWidth: 4, opacity: .88 }
    return { stroke: '#8db2c4', strokeWidth: 2.5, opacity: .42 }
  }

  return <main className="mesh-dashboard">
    <section className="mesh-heading">
      <div><div className="mesh-eyebrow">PILLAR 03 / NETWORK INTELLIGENCE</div><h1>Mesh topology <span>& routing</span></h1>
        <p>Discover live IoT nodes, inspect connected paths, simulate failures and search the AVL-indexed telemetry history.</p></div>
      <div className="mesh-heading-actions"><span className={`mesh-live ${error ? 'is-down' : ''}`}>● {error ? 'API disconnected' : 'LIVE SIMULATION'}</span><button className="mesh-btn outline" onClick={() => void refresh()}>↻ Refresh</button></div>
    </section>

    {error && <div role="alert" className="mesh-message error">{error}</div>}
    {message && <div role="status" className="mesh-message success">{message}</div>}

    <section className="mesh-kpis" aria-label="Network metrics">
      <article><span>Network nodes</span><strong>{snapshot?.nodes.length ?? '—'}</strong><small>Including central gateway</small></article>
      <article><span>Reachable nodes</span><strong>{snapshot?.reachable ?? '—'}</strong><small>Connected to gateway (BFS)</small></article>
      <article><span>Online links</span><strong>{snapshot?.activeLinks ?? '—'}</strong><small>Weighted bidirectional edges</small></article>
      <article><span>Minimum tree cost</span><strong>{snapshot?.mstTotalCost.toFixed(1) ?? '—'}</strong><small>Prim's minimum spanning tree</small></article>
      <article className={(snapshot?.unreachable.length ?? 0) ? 'attention' : ''}><span>Isolated / offline</span><strong>{snapshot?.unreachable.length ?? '—'}</strong><small>Disconnected from gateway</small></article>
    </section>

    <section className="mesh-layout">
      <aside className="mesh-panel mesh-node-panel">
        <div className="mesh-panel-heading"><h2>Device explorer</h2><span>{filtered.length} shown</span></div>
        <label className="mesh-field">Find MAC, sensor or location <input aria-label="Search mesh nodes by MAC, sensor or location" value={search} onChange={e => setSearch(e.target.value)} placeholder="Search e.g. 02:53 or Pump" /></label>
        <div className="mesh-nodes">
          {filtered.map(n => <button key={n.id} className={`mesh-device ${selectedId === n.id ? 'active' : ''}`} onClick={() => setSelectedId(n.id)}>
            <span className={`mesh-node-icon ${n.online ? 'up' : 'down'}`}>{n.category === 'Actuator' ? '⚙' : n.category === 'Power Consumption' ? 'ϟ' : '◉'}</span>
            <span className="mesh-device-meta"><strong>{n.name}</strong><small>{n.location}</small><code>{n.mac}</code></span>
            <span className={`mesh-dot ${n.online ? 'up' : 'down'}`} title={n.health} /></button>)}
          {!filtered.length && <p className="mesh-empty">No matching nodes. Register a sensor in Pillar 01.</p>}
        </div>
        <div className="mesh-legend"><span><i className="lg-route" /> Selected route</span><span><i className="lg-mst" /> MST (optional)</span><span><i className="lg-offline" /> Offline link</span></div>
      </aside>

      <div className="mesh-panel mesh-canvas-panel">
        <div className="mesh-panel-heading"><div><h2>Live network map</h2><p>Interactive weighted graph · click any node to inspect</p></div>
          <label className="mesh-toggle"><input type="checkbox" checked={showMst} onChange={e => setShowMst(e.target.checked)} /> Overlay MST</label></div>
        <div className="mesh-canvas">
          <svg viewBox="0 0 1000 640" role="img" aria-label="Graph of gateway and sensor nodes, with weighted links, offline edges and highlighted route">
            <defs><pattern id="mesh-grid" width="46" height="46" patternUnits="userSpaceOnUse"><path d="M 46 0 L 0 0 0 46" fill="none" stroke="#dce9f1" strokeWidth="1" /></pattern><filter id="mesh-glow"><feGaussianBlur stdDeviation="5" result="blur" /><feMerge><feMergeNode in="blur" /><feMergeNode in="SourceGraphic" /></feMerge></filter></defs>
            <rect x="0" y="0" width="1000" height="640" fill="url(#mesh-grid)" />
            {snapshot?.links.map(edge => {
              const a = lookup.get(edge.from), b = lookup.get(edge.to)
              if (!a || !b) return null
              const chosen = routedLinks.has(edge.id)
              return <g key={edge.id}>
                <line x1={a.x} y1={a.y} x2={b.x} y2={b.y} {...edgeStyle(edge)} strokeLinecap="round" />
                <g transform={`translate(${(a.x + b.x) / 2},${(a.y + b.y) / 2})`}><rect x="-18" y="-10" width="36" height="20" rx="8" fill={chosen ? '#d6fffb' : '#f2f7fb'} stroke={chosen ? '#1bc8b8' : '#dae7ed'} /><text textAnchor="middle" y="4" fontSize="11" fontWeight="700" fill="#42627b">{edge.cost}</text></g>
              </g>
            })}
            {snapshot?.nodes.map(node => {
              const active = node.id === selectedId, onRoute = routedNodes.has(node.id)
              return <g key={node.id} tabIndex={0} role="button" aria-label={`${node.name}, ${node.online ? 'online' : 'offline'}`} onClick={() => { if (!node.isGateway) setSelectedId(node.id) }} onKeyDown={e => { if (!node.isGateway && (e.key === 'Enter' || e.key === ' ')) { e.preventDefault(); setSelectedId(node.id) } }} style={{ cursor: node.isGateway ? 'default' : 'pointer' }}>
                {(active || onRoute) && <circle cx={node.x} cy={node.y} r={node.isGateway ? 55 : 41} fill="none" stroke={active ? '#19c6c2' : '#9bded7'} strokeWidth="2" strokeDasharray="5 5" />}
                <circle cx={node.x} cy={node.y} r={node.isGateway ? 34 : 27} fill={node.isGateway ? '#142e4b' : !node.online ? '#d3dbe3' : active ? '#e1fffb' : '#ffffff'} stroke={node.isGateway ? '#34d7cf' : !node.online ? '#aebbc9' : active ? '#03bcb4' : '#9bb5c7'} strokeWidth={node.isGateway ? 4 : 3} filter={active ? 'url(#mesh-glow)' : undefined} />
                <text x={node.x} y={node.y + 6} textAnchor="middle" fontSize={node.isGateway ? 21 : 17} fontWeight="900" fill={node.isGateway ? '#58f1e5' : !node.online ? '#95a6b4' : '#32708b'}>{node.isGateway ? '✣' : node.category === 'Actuator' ? '⚙' : node.category === 'Power Consumption' ? 'ϟ' : '●'}</text>
                <rect x={node.x - 82} y={node.y + (node.isGateway ? 39 : 31)} width="164" height="25" rx="9" fill="#ffffff" stroke="#dbe7ec" />
                <text x={node.x} y={node.y + (node.isGateway ? 56 : 48)} textAnchor="middle" fontSize="11" fontWeight="750" fill="#354e64">{label(node)}</text>
                {!node.online && <circle cx={node.x + 20} cy={node.y - 21} r="8" fill="#f36e7c" stroke="#fff" strokeWidth="2" />}
              </g>
            })}
          </svg>
          {!snapshot && <div className="mesh-loading">Connecting to Smart-X network…</div>}
        </div>
        <div className="mesh-canvas-footer"><span>Gateway is the source. Solid aqua edges = selected route. Purple edges = Prim MST.</span><strong>LINK COSTS ARE SIMULATED WEIGHTS</strong></div>
        <div className="mesh-traversal"><div><strong>Gateway BFS traversal</strong><p>{(snapshot?.bfsOrder ?? []).map(id => shortId(id)).join(' → ') || 'Awaiting topology'}</p></div><div><strong>Gateway DFS traversal</strong><p>{(snapshot?.dfsOrder ?? []).map(id => shortId(id)).join(' → ') || 'Awaiting topology'}</p></div></div>
      </div>

      <aside className="mesh-panel mesh-detail-panel">
        <div className="mesh-panel-heading"><h2>Route inspector</h2><span className="mesh-accent-tag">LIVE</span></div>
        {selected ? <>
          <div className="mesh-sensor-title"><span className={`mesh-status-mark ${selected.online ? '' : 'inactive'}`}>●</span><div><strong>{selected.name}</strong><small>{selected.mac}</small></div></div>
          <dl className="mesh-details"><div><dt>Deployment</dt><dd>{selected.location}</dd></div><div><dt>Device health</dt><dd>{selected.health}</dd></div><div><dt>Last heartbeat</dt><dd>{moment(selected.lastSeen)}</dd></div><div><dt>Current telemetry</dt><dd>{selected.lastBoolean !== null ? String(selected.lastBoolean) : selected.lastNumber?.toFixed(2) ?? 'Not yet sampled'}</dd></div></dl>
          <div className="mesh-section-label">PATH CALCULATION</div>
          <div className="mesh-segmented"><button className={routing === 'shortest' ? 'active' : ''} onClick={() => setRouting('shortest')}>Dijkstra</button><button className={routing === 'mst' ? 'active' : ''} onClick={() => setRouting('mst')}>Prim / MST</button></div>
          <div className={`mesh-route-result ${!route?.found ? 'no-route' : ''}`}>
            <span>{route?.found ? 'CONNECTED PATH' : 'NO REACHABLE PATH'}</span>
            <strong>{route?.found ? `${route.totalCost.toFixed(2)} cost` : 'Disconnected'}</strong>
            <small>{route?.found ? `${route.hops} wireless hops` : 'Check offline devices or missing links'}</small>
            {route?.found && <div className="mesh-hop-list">{route.nodeIds.map((id, i) => <span key={id}>{lookup.get(id)?.isGateway ? 'Gateway' : lookup.get(id)?.name ?? shortId(id)}{i < route.nodeIds.length - 1 && <b> ↓ </b>}</span>)}</div>}
          </div>
          <p className="mesh-explanation">{route?.explanation ?? 'Choose a sensor to calculate a gateway path.'}</p>
          <div className="mesh-section-label">FAILURE INJECTION · DEMO ONLY</div>
          <button className={`mesh-btn full ${selected.simulatedOffline ? 'good' : 'danger'}`} disabled={busy} onClick={() => void perform(() => selected.simulatedOffline ? meshApi.restore(selected.id) : meshApi.offline(selected.id), selected.simulatedOffline ? 'Mesh simulation restored.' : 'Mesh node disabled; alternative paths recalculated.')}>{selected.simulatedOffline ? '↗ Restore simulated node' : '⚡ Simulate node failure'}</button>
          <small className="mesh-disclaimer">Simulated failure changes routing only. It does not switch off physical devices or block incoming telemetry.</small>
        </> : <p className="mesh-empty">Choose a sensor in the device explorer.</p>}
      </aside>
    </section>

    <section className="mesh-lower">
      <article className="mesh-panel mesh-history-panel">
        <div className="mesh-panel-heading"><div><h2>Timestamp-indexed telemetry</h2><p>Custom AVL index · time-range search · existing Part 2 processed readings</p></div><span className="mesh-accent-tag">O(log n + k)</span></div>
        <div className="mesh-history-controls">
          <label>From (optional)<input type="datetime-local" value={from} onChange={e => setFrom(e.target.value)} /></label>
          <label>To (optional)<input type="datetime-local" value={to} onChange={e => setTo(e.target.value)} /></label>
          <label>Result limit<select value={limit} onChange={e => setLimit(Number(e.target.value))}><option value={30}>30 latest</option><option value={80}>80 latest</option><option value={200}>200 latest</option><option value={500}>500 latest</option></select></label>
          <button className="mesh-btn primary" disabled={!selectedId} onClick={() => void loadHistory()}>Query time range</button>
        </div>
        <div className="mesh-avl-stats"><div><span>Indexed packets</span><strong>{history?.indexCount ?? '—'}</strong></div><div><span>AVL tree height</span><strong>{history?.treeHeight ?? '—'}</strong></div><div><span>Nodes visited</span><strong>{history?.treeNodesVisited ?? '—'}</strong></div><div><span>Returned</span><strong>{history?.readings.length ?? '—'}</strong></div></div>
        <div className="mesh-trend" aria-label="Selected device numeric telemetry trend">
          {history?.readings.some(r => r.numberValue !== null) ? <svg viewBox="0 0 900 158" preserveAspectRatio="none"><line x1="0" y1="139" x2="900" y2="139" stroke="#c9dce5" strokeDasharray="4 5" /><polyline points={pathPoints(history.readings)} fill="none" stroke="#03aaa9" strokeWidth="3" strokeLinejoin="round" /></svg> : <span>Numeric telemetry will plot here after packets are ingested.</span>}
        </div>
        <div className="mesh-table-scroll"><table><thead><tr><th>Timestamp</th><th>Reading</th><th>Severity</th><th>Queue lane</th><th>Source</th></tr></thead><tbody>{history?.readings.map(reading => <tr key={reading.id}><td>{new Date(reading.recordedAt).toLocaleString('en-ZA')}</td><td className="mono">{prettyReading(reading)}</td><td><span className={`mesh-severity ${reading.severity.toLowerCase()}`}>{reading.severity}</span></td><td>{reading.queueLane}</td><td>{reading.source}</td></tr>)}{!history?.readings.length && <tr><td colSpan={5}>No matching processed readings yet. Wait for the ESP32 simulator or use Pillar 01 telemetry ingestion.</td></tr>}</tbody></table></div>
      </article>

      <aside className="mesh-panel mesh-lab-panel"><div className="mesh-panel-heading"><div><h2>Topology lab</h2><p>Edit a simulated wireless connection</p></div></div>
        <label>Node A<select value={linkFrom} onChange={e => setLinkFrom(e.target.value)}>{snapshot?.nodes.map(n => <option value={n.id} key={n.id}>{n.name}</option>)}</select></label>
        <label>Node B<select value={linkTo} onChange={e => setLinkTo(e.target.value)}><option value="">Select destination</option>{snapshot?.nodes.filter(n => n.id !== linkFrom).map(n => <option value={n.id} key={n.id}>{n.name}</option>)}</select></label>
        <label>Link weight (0.1–100)<input type="number" min="0.1" max="100" step="0.1" value={weight} onChange={e => setWeight(e.target.value)} /></label>
        <div className="mesh-lab-actions"><button className="mesh-btn primary" disabled={busy || !linkTo || linkTo === linkFrom} onClick={() => void perform(() => meshApi.link(linkFrom, linkTo, Number(weight)), 'Mesh link added or updated.')}>Save link</button><button className="mesh-btn outline" disabled={busy || !linkTo || linkTo === linkFrom} onClick={() => void perform(() => meshApi.unlink(linkFrom, linkTo), 'Mesh link removed.')}>Remove</button></div>
        <button className="mesh-btn outline full" disabled={busy} onClick={() => void perform(meshApi.reset, 'Demo topology and simulated failures reset.')}>↺ Reset demo network</button>
        <hr />
        <div className="mesh-section-label">INDEPENDENT ALGORITHM CHECK</div>
        <p>Prim and Kruskal should agree on the cost of the same connected component.</p>
        <div className={`mesh-check ${evidence?.primMatchesKruskal ? 'pass' : 'fail'}`}><span>{evidence?.primMatchesKruskal ? '✓' : '—'}</span><strong>{evidence?.primMatchesKruskal ? 'MST cost agreement' : 'Awaiting algorithm check'}</strong></div>
        <dl className="mesh-details"><div><dt>Prim</dt><dd>{evidence?.primCost.toFixed(2) ?? '—'}</dd></div><div><dt>Kruskal</dt><dd>{evidence?.kruskalCost.toFixed(2) ?? '—'}</dd></div></dl>
        <p className="mesh-explanation">The MST optimises the network as a whole; Dijkstra optimises a single route. Edge weights are illustrative, not measured radio energy.</p>
      </aside>
    </section>
    <footer className="mesh-footer">SMART·X / PROG7312 · PART 3 <span>In-memory demonstrator · not for production control of physical devices</span></footer>
  </main>
}
