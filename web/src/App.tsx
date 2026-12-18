import { lazy, Suspense } from 'react'
import { Navigate, NavLink, Route, Routes } from 'react-router'
import SetupPage from './pages/SetupPage'

// Code splitting: each page is downloaded only when the user opens it.
const ChatPage = lazy(() => import('./pages/ChatPage'))
const ExplorerPage = lazy(() => import('./pages/ExplorerPage'))
const DocumentsPage = lazy(() => import('./pages/DocumentsPage'))

export default function App() {
  return (
    <>
      <nav className="topnav">
        <span className="brand">OrderPilot AI</span>
        <NavLink to="/chat">Ask OrderPilot</NavLink>
        <NavLink to="/explorer">Data explorer</NavLink>
        <NavLink to="/documents">Documents</NavLink>
        <NavLink to="/setup">Setup check</NavLink>
      </nav>
      <Suspense fallback={<main><p className="sub">Loading…</p></main>}>
        <Routes>
          <Route path="/" element={<Navigate to="/chat" replace />} />
          <Route path="/chat" element={<ChatPage />} />
          <Route path="/explorer" element={<ExplorerPage />} />
          <Route path="/documents" element={<DocumentsPage />} />
          <Route path="/setup" element={<SetupPage />} />
          <Route path="*" element={<main><h1>Page not found</h1></main>} />
        </Routes>
      </Suspense>
    </>
  )
}
