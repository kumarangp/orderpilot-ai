import { Suspense } from 'react'
import { NavLink, Outlet, useLocation } from 'react-router'
import { MANUAL_MENU } from './menu'

// Layout route: the sidebar stays put while <Outlet /> swaps the screen (nested routing).
// Each screen is lazy-loaded, so this Suspense keeps the sidebar visible while one downloads.
export default function ManualLayout() {
  const location = useLocation()
  const flash = (location.state as { flash?: string } | null)?.flash   // message passed by navigate() after a save

  return (
    <main className="wide manual-shell">
      <aside className="side" aria-label="Traditional way menu">
        {MANUAL_MENU.map((g) => (
          <nav key={g.group} aria-label={g.group} className={`grp grp-${g.group.toLowerCase()}`}>
            <h4>{g.group}</h4>
            {g.links.map((l) => <NavLink key={l.to} to={l.to}>{l.label}</NavLink>)}
          </nav>
        ))}
      </aside>
      <section className="manual-main">
        {flash && <div className="flash" role="status">{flash}</div>}
        <Suspense fallback={<p className="muted">Loading…</p>}>
          <Outlet />
        </Suspense>
      </section>
    </main>
  )
}
