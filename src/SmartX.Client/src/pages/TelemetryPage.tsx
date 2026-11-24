import { useCallback, useEffect, useMemo, useState } from 'react'
import * as signalR from '@microsoft/signalr'
import { API_BASE, api } from '../api/client'
import { SMARTX_STAGE } from '../stage'
import type { AnomalyRecord, DashboardSummary, SensorProfile, TelemetryView } from '../types'
import { MetricCard } from '../components/MetricCard'
import { SensorRegistrationForm } from '../components/SensorRegistrationForm'
import { SensorTable } from '../components/SensorTable'
import { TelemetrySimulator } from '../components/TelemetrySimulator'
import { TelemetrySparkline } from '../components/TelemetrySparkline'
import { OperatorDemo } from '../components/OperatorDemo'
import { BatchLoadTester } from '../components/BatchLoadTester'
import { DeploymentValidatorPanel } from '../components/DeploymentValidatorPanel'
import { AttachmentUploader } from '../components/AttachmentUploader'
import { AnomalySpotlight } from '../components/AnomalySpotlight'

interface SignalOption {
  key: string
  deviceId: string
  metric: string
  unit: string
  label: string
}

function thresholdFor(metric: string): { value: number; label: string } | undefined {
  const normalized = metric.toLowerCase()
  if (normalized.includes('moisture')) return { value: 20, label: 'Critical below 20%' }
  if (normalized.includes('temperature')) return { value: 45, label: 'Critical above 45°C' }
  if (normalized.includes('power')) return { value: 5000, label: 'Critical above 5000 W' }
  return undefined
}

export function TelemetryPage({ goHome }: { goHome: () => void }) {
  const [sensors, setSensors] = useState<SensorProfile[]>([])
  const [telemetry, setTelemetry] = useState<TelemetryView[]>([])
  const [anomalies, setAnomalies] = useState<AnomalyRecord[]>([])
  const [summary, setSummary] = useState<DashboardSummary | null>(null)
  const [apiOnline, setApiOnline] = useState(false)
  const [live, setLive] = useState(false)
  const [trendKey, setTrendKey] = useState('')

  const refresh = useCallback(async () => {
    try {
      const sensorData = SMARTX_STAGE >= 2 ? await api.sensors() : []
      const telemetryData = SMARTX_STAGE >= 3 ? await api.telemetry(160) : []
      setSensors(sensorData)
      setTelemetry(telemetryData)
      setApiOnline(true)
      if (SMARTX_STAGE >= 8) setAnomalies(await api.anomalies())
      if (SMARTX_STAGE >= 9) setSummary(await api.summary())
    } catch {
      setApiOnline(false)
    }
  }, [])

  useEffect(() => {
    refresh()
    const timer = window.setInterval(refresh, 5000)
    return () => window.clearInterval(timer)
  }, [refresh])

  useEffect(() => {
    if (SMARTX_STAGE < 8) return
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`${API_BASE}/hubs/telemetry`)
      .withAutomaticReconnect()
      .build()

    connection.on('telemetryReceived', (item: TelemetryView) => setTelemetry(current => [item, ...current].slice(0, 160)))
    connection.on('anomalyRaised', (item: AnomalyRecord) => setAnomalies(current => [item, ...current.filter(x => x.id !== item.id)].slice(0, 50)))
    connection.onreconnecting(() => setLive(false))
    connection.onreconnected(() => setLive(true))
    connection.onclose(() => setLive(false))
    connection.start().then(() => setLive(true)).catch(() => setLive(false))
    return () => { void connection.stop() }
  }, [])

  const numericTelemetry = useMemo(() => telemetry.filter(x => x.numericValue !== null), [telemetry])

  const signalOptions = useMemo<SignalOption[]>(() => {
    const map = new Map<string, SignalOption>()
    for (const item of numericTelemetry) {
      const key = `${item.deviceId}::${item.metric}`
      if (map.has(key)) continue
      const sensorName = sensors.find(s => s.id === item.deviceId)?.displayName ?? item.deviceId.slice(0, 8)
      map.set(key, { key, deviceId: item.deviceId, metric: item.metric, unit: item.unit, label: `${sensorName} · ${item.metric}` })
    }
    return [...map.values()]
  }, [numericTelemetry, sensors])

  useEffect(() => {
    if (signalOptions.length === 0) {
      setTrendKey('')
      return
    }
    if (!signalOptions.some(x => x.key === trendKey)) setTrendKey(signalOptions[0].key)
  }, [signalOptions, trendKey])

  const selectedSignal = signalOptions.find(x => x.key === trendKey) ?? signalOptions[0]
  const trendItems = selectedSignal
    ? numericTelemetry.filter(x => x.deviceId === selectedSignal.deviceId && x.metric === selectedSignal.metric)
    : []
  const threshold = selectedSignal ? thresholdFor(selectedSignal.metric) : undefined
  const orderedTrendItems = [...trendItems].sort((a, b) => new Date(b.timestamp).getTime() - new Date(a.timestamp).getTime())
  const currentValue = orderedTrendItems[0]?.numericValue

  return <main className="dashboard-shell">
    <header className="topbar">
      <button className="brand" onClick={goHome}><span className="brand-mark">X</span><div><strong>Smart-X</strong><small>Data Ingestion Gateway</small></div></button>
      <div className="topbar-status"><span className={`connection ${apiOnline ? 'up' : 'down'}`}>{apiOnline ? 'API online' : 'API offline'}</span>{SMARTX_STAGE >= 8 && <span className={`connection ${live ? 'up' : 'warn'}`}>{live ? 'Live stream' : 'Polling fallback'}</span>}<span className="stage-chip">Part 1 · Telemetry Gateway</span></div>
    </header>

    <section className="dashboard-content">
      <div className="page-heading"><div><span className="eyebrow">Pillar 01 · active</span><h1>Sensor Data Ingestion & Telemetry</h1><p>Register edge devices, push strongly typed values and investigate abnormal behaviour without losing context.</p></div><button className="secondary" onClick={refresh}>Refresh now</button></div>

      <div className="metrics-row">
        <MetricCard label="Registered sensors" value={summary?.registeredSensors ?? sensors.length} detail="MAC / node ID registry" />
        <MetricCard label="Connected" value={summary?.connectedSensors ?? sensors.filter(x => x.lastSeen).length} detail="Recent telemetry" tone="good" />
        <MetricCard label="Active anomalies" value={summary?.activeAnomalies ?? anomalies.filter(x => !x.acknowledged).length} detail="Needs investigation" tone={anomalies.some(x => !x.acknowledged && x.severity === 3) ? 'critical' : 'normal'} />
        <MetricCard label="Packets ingested" value={(summary?.totalTelemetryPackets ?? telemetry.length).toLocaleString()} detail={summary ? `${summary.bufferedTelemetryPackets.toLocaleString()} retained in typed buffers` : 'Strongly typed streams'} />
      </div>

      {SMARTX_STAGE >= 3 && <section className="panel trend-panel">
        <div className="panel-heading trend-heading">
          <div><span className="eyebrow">Visual telemetry feedback</span><h2>Selected signal trend</h2></div>
          <div className="trend-controls">
            {signalOptions.length > 0 && <label className="trend-selector"><span>Signal</span><select value={selectedSignal?.key ?? ''} onChange={e => setTrendKey(e.target.value)}>{signalOptions.map(option => <option key={option.key} value={option.key}>{option.label}</option>)}</select></label>}
            <span className="status-pill">{trendItems.length} samples</span>
          </div>
        </div>
        {selectedSignal && <div className="signal-summary"><div><span>Current</span><strong>{currentValue ?? '—'} {selectedSignal.unit}</strong></div><div><span>Metric</span><strong>{selectedSignal.metric}</strong></div>{threshold && <div className="threshold-summary"><span>Alert threshold</span><strong>{threshold.label}</strong></div>}</div>}
        <TelemetrySparkline items={trendItems} threshold={threshold?.value} />
        <div className="telemetry-strip">{orderedTrendItems.slice(0, 8).map((x, i) => <div key={`${x.timestamp}-${i}`}><strong>{x.metric}</strong><span>{x.numericValue} {x.unit}</span><small>{new Date(x.timestamp).toLocaleTimeString()}</small></div>)}</div>
      </section>}

      {SMARTX_STAGE >= 8 && <AnomalySpotlight anomalies={anomalies} onAcknowledged={refresh} />}
      <div className="two-column">{SMARTX_STAGE >= 2 && <SensorRegistrationForm onCreated={() => refresh()} />}{SMARTX_STAGE >= 3 && <TelemetrySimulator sensors={sensors} onIngested={refresh} />}</div>
      {SMARTX_STAGE >= 2 && <SensorTable sensors={sensors} />}
      {SMARTX_STAGE >= 4 && <OperatorDemo />}
      {SMARTX_STAGE >= 5 && <BatchLoadTester onSeeded={refresh} />}
      {SMARTX_STAGE >= 6 && <DeploymentValidatorPanel />}
      {SMARTX_STAGE >= 7 && <AttachmentUploader sensors={sensors} />}
    </section>
  </main>
}
