import type { AnomalyRecord, AttachmentMetadata, DashboardSummary, DeploymentValidationResult, SensorProfile, TelemetryView } from '../types'

export const API_BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined)?.replace(/\/$/, '') ?? 'http://localhost:5088'

async function parseError(response: Response): Promise<string> {
  try {
    const body = await response.json()
    if (body?.errors) return Object.values(body.errors).flat().join(' ')
    if (body?.detail) return body.detail
    if (body?.error) return body.error
  } catch { /* ignore non-JSON body */ }
  return `${response.status} ${response.statusText}`
}

async function request<T>(path: string, options?: RequestInit): Promise<T> {
  const response = await fetch(`${API_BASE}${path}`, {
    ...options,
    headers: { ...(options?.body instanceof FormData ? {} : { 'Content-Type': 'application/json' }), ...(options?.headers ?? {}) }
  })
  if (!response.ok) throw new Error(await parseError(response))
  if (response.status === 204) return undefined as T
  return response.json() as Promise<T>
}

export const api = {
  health: () => request<{ status: string; stage: number }>('/api/health'),
  sensors: () => request<SensorProfile[]>('/api/sensors'),
  registerSensor: (body: { uniqueIdentifier: string; displayName: string; location: string; category: number }) => request<SensorProfile>('/api/sensors', { method: 'POST', body: JSON.stringify(body) }),
  deleteSensor: (id: string) => request<void>(`/api/sensors/${id}`, { method: 'DELETE' }),
  telemetry: (limit = 100) => request<TelemetryView[]>(`/api/telemetry/recent?limit=${limit}`),
  deviceTelemetry: (deviceId: string, metric?: string, limit = 20) => {
    const query = new URLSearchParams({ limit: String(limit) })
    if (metric) query.set('metric', metric)
    return request<TelemetryView[]>(`/api/telemetry/device/${deviceId}?${query.toString()}`)
  },
  ingestFloat: (body: unknown) => request<{ accepted: boolean; anomaly?: AnomalyRecord | null }>('/api/telemetry/float', { method: 'POST', body: JSON.stringify(body) }),
  ingestInt: (body: unknown) => request<{ accepted: boolean; anomaly?: AnomalyRecord | null }>('/api/telemetry/int', { method: 'POST', body: JSON.stringify(body) }),
  ingestBool: (body: unknown) => request<{ accepted: boolean; anomaly?: AnomalyRecord | null }>('/api/telemetry/bool', { method: 'POST', body: JSON.stringify(body) }),
  operatorDemo: (meter1Watts: number, meter2Watts: number) => request<{ aggregate: { watts: number }; delta: { watts: number }; meter1Higher: boolean }>('/api/operator-demo', { method: 'POST', body: JSON.stringify({ meter1Watts, meter2Watts }) }),
  analyzeBatch: (batches: number[][]) => request<{ batchCount: number; readingCount: number; minimum: number; maximum: number; average: number; optimizedListPreview: number[] }>('/api/batches/analyze', { method: 'POST', body: JSON.stringify(batches) }),
  seed: (devices = 30, readings = 20) => request<{ seedRun: number; devicesCreated: number; totalPackets: number }>(`/api/seed?devices=${devices}&readingsPerDevice=${readings}`, { method: 'POST' }),
  validateDeployment: (tree: unknown) => request<DeploymentValidationResult>('/api/deployment/validate', { method: 'POST', body: JSON.stringify(tree) }),
  anomalies: () => request<AnomalyRecord[]>('/api/anomalies?limit=50'),
  acknowledge: (id: string) => request<void>(`/api/anomalies/${id}/acknowledge`, { method: 'POST' }),
  summary: () => request<DashboardSummary>('/api/dashboard/summary'),
  attachments: (sensorId: string) => request<AttachmentMetadata[]>(`/api/sensors/${sensorId}/attachments`),
  uploadAttachment: async (sensorId: string, file: File, kind: string) => {
    const form = new FormData(); form.append('file', file); form.append('kind', kind)
    return request<AttachmentMetadata>(`/api/sensors/${sensorId}/attachments`, { method: 'POST', body: form })
  },
  attachmentUrl: (sensorId: string, attachmentId: string) => `${API_BASE}/api/sensors/${sensorId}/attachments/${attachmentId}`
}
