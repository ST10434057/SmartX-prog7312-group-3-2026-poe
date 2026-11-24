export const BASE = (import.meta.env.VITE_API_BASE_URL as string | undefined) || 'http://localhost:5088';
export interface Device {
  id: string; mac: string; name: string; category: string; location: string;
  metric: string; unit: string; min: number | null; max: number | null;
  overrideMode: 'AUTO' | 'ON' | 'OFF'; online: boolean; lastSeen: string;
  lastNumber: number | null; lastBoolean: boolean | null; health: string;
}
export interface Reading {
  id: number; deviceId: string; recordedAt: string; valueType: 'float' | 'integer' | 'boolean';
  numberValue: number | null; booleanValue: boolean | null; unit: string;
  severity: string; source: string; queueLane: string;
}
export interface Alert {
  key: string; deviceId: string; deviceName: string; type: string;
  severity: string; message: string; since: string;
}
export interface IncidentJournalEntry {
  id: number; key: string; deviceId: string; deviceName: string;
  severity: string; transition: 'OPENED' | 'RESOLVED'; message: string; at: string;
}
export interface Insight {
  id: string; deviceId: string; deviceName: string; severity: string;
  heading: string; explanation: string; suggestedMode: string; evidenceCount: number; basis: string;
}
export interface Command {
  id: number; deviceId: string; deviceName: string; mode: string;
  previousMode: string; isUndo: boolean; at: string;
}
export interface Activity { id: number; type: string; message: string; at: string; }
export interface QueueCounters {
  accepted: number; processed: number; priorityProcessed: number; rejected: number;
  fifoDepth: number; priorityDepth: number;
}
export interface Snapshot {
  devices: Device[]; recent: Reading[]; alerts: Alert[]; insights: Insight[];
  commands: Command[]; activities: Activity[]; queues: QueueCounters;
  searchCount: number; connected: number; generatedAt: string;
  duplicateAlertsSuppressed: number; incidentJournal: IncidentJournalEntry[]; undoDepth: number;
}
export interface Attachment {
  id: string; deviceId: string; originalName: string; storedName: string;
  mediaType: string; size: number; at: string;
}
export async function api<T>(path: string, init?: RequestInit): Promise<T> {
  const res = await fetch(`${BASE}${path}`, init);
  if (!res.ok) {
    let message = `Request failed (${res.status})`;
    try { const body: { error?: string } = await res.json(); message = body.error || message; }
    catch { /* HTTP errors may have no JSON body */ }
    throw new Error(message);
  }
  if (res.status === 204) return undefined as T;
  const body = await res.text();
  return body ? JSON.parse(body) as T : undefined as T;
}
export function json(method: string, data?: unknown): RequestInit {
  return { method, headers: { 'Content-Type': 'application/json' }, body: data === undefined ? undefined : JSON.stringify(data) };
}
export const formatTime = (value?: string): string => value
  ? new Date(value).toLocaleTimeString('en-ZA', { hour: '2-digit', minute: '2-digit', second: '2-digit' }) : '—';
export const formatValue = (reading: Reading): string =>
  reading.booleanValue !== null ? String(reading.booleanValue).toUpperCase() : `${reading.numberValue?.toFixed(2) ?? '—'} ${reading.unit}`;
export const deviceValue = (d: Device): string => d.lastBoolean !== null
  ? (d.lastBoolean ? 'ON' : 'OFF') : d.lastNumber === null ? 'Awaiting data' : `${d.lastNumber.toFixed(1)} ${d.unit}`;
