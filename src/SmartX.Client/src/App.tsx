import { useState } from 'react'
import { HomePage } from './pages/HomePage'
import { TelemetryPage } from './pages/TelemetryPage'
import { StreamPage } from './StreamPage'
import { MeshPage } from './MeshPage'
import './styles.css'

type Page = 'home' | 'telemetry' | 'stream' | 'mesh'
export default function App() {
  const [page, setPage] = useState<Page>('home')
  const [openedTelemetry, setOpenedTelemetry] = useState(false)
  const [openedStream, setOpenedStream] = useState(false)
  const [openedMesh, setOpenedMesh] = useState(false)
  const navigate = (target: Page) => {
    if (target === 'telemetry') setOpenedTelemetry(true)
    if (target === 'stream') setOpenedStream(true)
    if (target === 'mesh') setOpenedMesh(true)
    setPage(target)
  }
  return <>
    <nav className="unified-navigation" aria-label="Smart-X main navigation">
      <strong>SMART·X</strong>
      <button className={page === 'home' ? 'chosen' : ''} onClick={() => navigate('home')}>Overview</button>
      <button className={page === 'telemetry' ? 'chosen' : ''} onClick={() => navigate('telemetry')}>01 · Sensor ingestion</button>
      <button className={page === 'stream' ? 'chosen' : ''} onClick={() => navigate('stream')}>02 · Live command stream</button>
      <button className={page === 'mesh' ? 'chosen' : ''} onClick={() => navigate('mesh')}>03 · Mesh topology & routing</button>
    </nav>
    <div hidden={page !== 'home'}><HomePage openTelemetry={() => navigate('telemetry')} openStream={() => navigate('stream')} openMesh={() => navigate('mesh')}/></div>
    {openedTelemetry && <div hidden={page !== 'telemetry'}><TelemetryPage goHome={() => navigate('home')}/></div>}
    {openedStream && <div hidden={page !== 'stream'} className="integrated-stream"><StreamPage/></div>}
    {openedMesh && <div hidden={page !== 'mesh'}><MeshPage/></div>}
  </>
}
