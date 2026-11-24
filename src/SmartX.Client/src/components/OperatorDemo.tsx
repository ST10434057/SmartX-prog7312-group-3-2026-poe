import { useState } from 'react'
import { api } from '../api/client'

export function OperatorDemo() {
  const [left, setLeft] = useState(1400), [right, setRight] = useState(850)
  const [result, setResult] = useState<string>('')
  async function run() {
    try { const r = await api.operatorDemo(left, right); setResult(`Meter1 + Meter2 = ${r.aggregate.watts} W · delta = ${r.delta.watts} W · Meter1 higher: ${r.meter1Higher ? 'yes' : 'no'}`) }
    catch (e) { setResult(e instanceof Error ? e.message : 'Operator demo failed.') }
  }
  return <section className="panel compact"><div className="panel-heading"><div><span className="eyebrow">Advanced OOP</span><h2>Operator overloading</h2></div></div><div className="inline-fields"><label>Meter 1 W<input type="number" value={left} onChange={e => setLeft(Number(e.target.value))} /></label><label>Meter 2 W<input type="number" value={right} onChange={e => setRight(Number(e.target.value))} /></label><button className="secondary" onClick={run}>Aggregate</button></div>{result && <p className="code-result">{result}</p>}</section>
}
