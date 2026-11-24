interface Props { label: string; value: string | number; detail?: string; tone?: 'normal' | 'good' | 'warning' | 'critical' }
export function MetricCard({ label, value, detail, tone = 'normal' }: Props) {
  return <article className={`metric-card tone-${tone}`}><span>{label}</span><strong>{value}</strong>{detail && <small>{detail}</small>}</article>
}
