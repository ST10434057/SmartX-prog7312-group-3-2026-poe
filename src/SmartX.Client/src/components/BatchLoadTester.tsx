import { useState } from 'react'
import { api } from '../api/client'

export function BatchLoadTester({ onSeeded }: { onSeeded: () => void }) {
  const [message, setMessage] = useState('')
  async function analyze() {
    try { const result = await api.analyzeBatch([[42.1, 43.5, 41.9], [55.2, 54.8], [35.5, 36.1, 38.2, 39.0]]); setMessage(`Jagged array: ${result.batchCount} batches → List<float> with ${result.readingCount} values · avg ${result.average.toFixed(2)}`) }
    catch (e) { setMessage(e instanceof Error ? e.message : 'Batch analysis failed.') }
  }
  async function seed() {
    setMessage('Seeding…')
    try { const r = await api.seed(40, 25); setMessage(`Seeded ${r.devicesCreated} devices and ${r.totalPackets.toLocaleString()} typed packets.`); onSeeded() }
    catch (e) { setMessage(e instanceof Error ? e.message : 'Seed failed.') }
  }
  return <section className="panel compact"><div className="panel-heading"><div><span className="eyebrow">Arrays → collections</span><h2>Gateway load proof</h2></div></div><p className="muted">Raw sequential batches enter as jagged arrays, then transfer into capacity-sized generic lists before ingestion.</p><div className="button-row"><button className="secondary" onClick={analyze}>Analyse sample batches</button><button className="primary" onClick={seed}>Seed 1,000 packets</button></div>{message && <p className="code-result">{message}</p>}</section>
}
