import type { SensorProfile } from '../types'

function categoryLabel(value: number) { return value === 1 ? 'Environmental' : value === 2 ? 'Power' : 'Actuator' }
export function SensorTable({ sensors }: { sensors: SensorProfile[] }) {
  return <section className="panel table-panel"><div className="panel-heading"><div><span className="eyebrow">Registry</span><h2>Registered sensors</h2></div><span className="status-pill">{sensors.length} devices</span></div><div className="table-wrap"><table><thead><tr><th>Device</th><th>Identifier</th><th>Location</th><th>Category</th><th>Last seen</th></tr></thead><tbody>{sensors.length === 0 && <tr><td colSpan={5} className="empty-cell">No sensors registered yet.</td></tr>}{sensors.map(s => <tr key={s.id}><td><strong>{s.displayName}</strong></td><td><code>{s.uniqueIdentifier}</code></td><td>{s.location}</td><td>{categoryLabel(s.category)}</td><td>{s.lastSeen ? new Date(s.lastSeen).toLocaleTimeString() : 'Waiting for data'}</td></tr>)}</tbody></table></div></section>
}
