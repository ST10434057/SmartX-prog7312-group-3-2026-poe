import { api, json, type Reading } from './streamApi'

export type MeshNode = {
  id: string; name: string; mac: string; category: string; location: string;
  online: boolean; simulatedOffline: boolean; health: string;
  x: number; y: number; metric: string; lastNumber: number | null;
  lastBoolean: boolean | null; lastSeen: string | null; isGateway: boolean
}
export type MeshLink = { id: string; from: string; to: string; cost: number }
export type MeshSnapshot = {
  nodes: MeshNode[]; links: MeshLink[]; mstLinks: MeshLink[]; mstTotalCost: number;
  reachable: number; unreachable: string[]; bfsOrder: string[]; dfsOrder: string[];
  activeLinks: number; onlineNodes: number; generatedAt: string; linkCostUnit: string
}
export type MeshRoute = {
  found: boolean; algorithm: string; start: string; destination: string;
  nodeIds: string[]; linkIds: string[]; totalCost: number; hops: number; explanation: string
}
export type MeshHistory = {
  nodeId: string; from: string | null; to: string | null;
  indexCount: number; treeHeight: number; treeNodesVisited: number;
  readings: Reading[]; dataStructure: string
}
export type AlgorithmEvidence = {
  tree: string; graph: string; bfs: string[]; dfs: string[];
  primCost: number; kruskalCost: number; primMatchesKruskal: boolean;
  shortestPath: string; note: string
}
export const meshApi = {
  overview: () => api<MeshSnapshot>('/api/mesh/overview'),
  route: (nodeId: string, algorithm: 'shortest' | 'mst') =>
    api<MeshRoute>(`/api/mesh/route/${encodeURIComponent(nodeId)}?algorithm=${algorithm}`),
  history: (nodeId: string, from: string, to: string, limit: number) => {
    const params = new URLSearchParams({ limit: String(limit) })
    if (from) params.set('from', new Date(from).toISOString())
    if (to) params.set('to', new Date(to).toISOString())
    return api<MeshHistory>(`/api/mesh/history/${encodeURIComponent(nodeId)}?${params.toString()}`)
  },
  evidence: () => api<AlgorithmEvidence>('/api/mesh/algorithm-evidence'),
  offline: (id: string) => api<{message:string}>(`/api/mesh/simulation/offline/${encodeURIComponent(id)}`, json('POST')),
  restore: (id: string) => api<{message:string}>(`/api/mesh/simulation/restore/${encodeURIComponent(id)}`, json('POST')),
  reset: () => api<MeshSnapshot>('/api/mesh/simulation/reset', json('POST')),
  link: (from: string, to: string, cost: number) => api<MeshLink>('/api/mesh/links', json('POST', { from, to, cost })),
  unlink: (from: string, to: string) => api<void>(`/api/mesh/links?from=${encodeURIComponent(from)}&to=${encodeURIComponent(to)}`, json('DELETE')),
}
