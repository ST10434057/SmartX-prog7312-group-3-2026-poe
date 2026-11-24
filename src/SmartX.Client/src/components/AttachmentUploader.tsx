import { ChangeEvent, useEffect, useState } from 'react'
import { api } from '../api/client'
import type { AttachmentMetadata, SensorProfile } from '../types'

export function AttachmentUploader({ sensors }: { sensors: SensorProfile[] }) {
  const [sensorId, setSensorId] = useState(''), [kind, setKind] = useState('log'), [file, setFile] = useState<File | null>(null), [items, setItems] = useState<AttachmentMetadata[]>([]), [message, setMessage] = useState('')
  const selected = sensorId || sensors[0]?.id || ''
  useEffect(() => { if (selected) api.attachments(selected).then(setItems).catch(() => setItems([])) }, [selected])
  function pick(e: ChangeEvent<HTMLInputElement>) { setFile(e.target.files?.[0] ?? null) }
  async function upload() { if (!selected || !file) { setMessage('Choose a sensor and file first.'); return } try { const created = await api.uploadAttachment(selected, file, kind); setItems(x => [created, ...x]); setMessage('Encrypted attachment uploaded successfully.') } catch (e) { setMessage(e instanceof Error ? e.message : 'Upload failed.') } }
  return <section className="panel"><div className="panel-heading"><div><span className="eyebrow">Multipart + encrypted at rest</span><h2>Device attachments</h2></div><span className="status-pill">8 MB max</span></div><div className="form-grid"><label>Sensor<select value={selected} onChange={e => setSensorId(e.target.value)}>{sensors.map(s => <option key={s.id} value={s.id}>{s.displayName}</option>)}</select></label><label>Attachment type<select value={kind} onChange={e => setKind(e.target.value)}><option value="configuration">Configuration</option><option value="photo">Deployment photo</option><option value="log">Hardware log</option></select></label><label>File<input type="file" accept=".txt,.log,.json,.yaml,.yml,.cfg,.conf,.png,.jpg,.jpeg,.webp,.pdf" onChange={pick} /></label><button className="secondary" onClick={upload}>Upload securely</button></div>{message && <p className="form-message">{message}</p>}<div className="attachment-list">{items.map(x => <a key={x.id} href={api.attachmentUrl(selected, x.id)} target="_blank" rel="noreferrer"><strong>{x.originalFileName}</strong><span>{x.kind} · {(x.sizeBytes / 1024).toFixed(1)} KB</span></a>)}</div></section>
}
