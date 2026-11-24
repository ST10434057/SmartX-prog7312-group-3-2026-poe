import { useState } from 'react'
import { api } from '../api/client'
import type { DeploymentValidationResult } from '../types'

const goodTree = { name: 'Facility A', nodeType: 'Facility', isConfigured: true, children: [{ name: 'Zone 1', nodeType: 'Zone', isConfigured: true, children: [{ name: 'Sub-Zone B', nodeType: 'SubZone', isConfigured: true, children: [{ name: 'ESP32-01', nodeType: 'Sensor', isConfigured: true, children: [] }] }] }] }

export function DeploymentValidatorPanel() {
  const [json, setJson] = useState(JSON.stringify(goodTree, null, 2)); const [result, setResult] = useState<DeploymentValidationResult | null>(null); const [error, setError] = useState('')
  async function validate() { try { setError(''); setResult(await api.validateDeployment(JSON.parse(json))) } catch (e) { setResult(null); setError(e instanceof Error ? e.message : 'Validation failed.') } }
  return <section className="panel"><div className="panel-heading"><div><span className="eyebrow">Recursion</span><h2>Deployment-tree validator</h2></div><span className="status-pill">Base case + depth guard</span></div><textarea className="json-editor" value={json} onChange={e => setJson(e.target.value)} spellCheck={false} /><button className="secondary" onClick={validate}>Validate recursively</button>{error && <p className="form-message">{error}</p>}{result && <div className={`validation-result ${result.isValid ? 'valid' : 'invalid'}`}><strong>{result.isValid ? 'Configuration valid' : 'Configuration issues found'}</strong><span>{result.nodesVisited} nodes visited · depth {result.maxDepth}</span>{result.issues.map((x, i) => <small key={i}>{x.path}: {x.message}</small>)}</div>}</section>
}
