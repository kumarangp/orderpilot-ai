import { lazy, Suspense } from 'react'
import { NavLink, Route, Routes } from 'react-router'
import SetupPage from './pages/SetupPage'

// Code splitting: the Explorer page is only downloaded when the user opens it.
const ExplorerPage = lazy(() => import('./pages/ExplorerPage'))

export default function App() {
  return (
    <>
      <nav className="topnav">
        <span className="brand">OrderPilot AI</span>
        <NavLink to="/" end>Setup check</NavLink>
        <NavLink to="/explorer">Data explorer</NavLink>
      </nav>
      <Suspense fallback={<main><p className="sub">Loading…</p></main>}>
        <Routes>
          <Route path="/" element={<SetupPage />} />
          <Route path="/explorer" element={<ExplorerPage />} />
          <Route path="*" element={<main><h1>Page not found</h1></main>} />
        </Routes>
      </Suspense>
    </>
  )
}
