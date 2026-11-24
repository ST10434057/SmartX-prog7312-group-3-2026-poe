import type { TelemetryView } from '../types'

export function TelemetrySparkline({ items, threshold }: { items: TelemetryView[]; threshold?: number }) {
  const numeric = items
    .filter(x => x.numericValue !== null)
    .sort((a, b) => new Date(a.timestamp).getTime() - new Date(b.timestamp).getTime())
    .slice(-24)

  if (numeric.length < 2) return <div className="empty-mini">Waiting for at least two numeric samples…</div>

  const values = numeric.map(x => x.numericValue as number)
  const domain = threshold === undefined ? values : [...values, threshold]
  const min = Math.min(...domain), max = Math.max(...domain), range = Math.max(0.001, max - min)
  const yFor = (value: number) => 44 - ((value - min) / range) * 38
  const points = values.map((v, i) => `${(i / (values.length - 1)) * 100},${yFor(v)}`).join(' ')
  const lastY = yFor(values[values.length - 1])

  return <svg className="sparkline" viewBox="0 0 100 48" preserveAspectRatio="none" role="img" aria-label="Chronological telemetry trend">
    {threshold !== undefined && <line className="threshold-line" x1="0" x2="100" y1={yFor(threshold)} y2={yFor(threshold)} />}
    <polyline points={points} fill="none" vectorEffect="non-scaling-stroke" />
    <circle className="latest-point" cx="100" cy={lastY} r="1.7" vectorEffect="non-scaling-stroke" />
  </svg>
}
