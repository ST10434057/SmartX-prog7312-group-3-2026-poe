export type SensorCategory = 1 | 2 | 3

export interface SensorProfile {
  id: string
  uniqueIdentifier: string
  displayName: string
  location: string
  category: SensorCategory
  registeredAt: string
  lastSeen: string | null
  enabled: boolean
}

export interface TelemetryView {
  deviceId: string
  metric: string
  valueType: 'float' | 'int' | 'bool'
  numericValue: number | null
  booleanValue: boolean | null
  unit: string
  timestamp: string
  correlationId?: string | null
}

export interface AnomalyRecord {
  id: string
  deviceId: string
  deviceName: string
  metric: string
  severity: 1 | 2 | 3
  summary: string
  detail: string
  recommendedAction: string
  numericValue: number | null
  timestamp: string
  acknowledged: boolean
}

export interface DashboardSummary {
  registeredSensors: number
  connectedSensors: number
  disconnectedSensors: number
  activeAnomalies: number
  totalTelemetryPackets: number
  bufferedTelemetryPackets: number
  lastIngestionAt: string | null
}

export interface AttachmentMetadata {
  id: string
  sensorId: string
  originalFileName: string
  contentType: string
  sizeBytes: number
  kind: string
  uploadedAt: string
}

export interface DeploymentValidationResult {
  isValid: boolean
  nodesVisited: number
  maxDepth: number
  issues: { path: string; message: string }[]
}
