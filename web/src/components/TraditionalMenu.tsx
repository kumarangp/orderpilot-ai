import { useEffect, useRef, useState } from 'react'
import { NavLink, useLocation } from 'react-router'
import { MANUAL_MENU } from '../pages/manual/menu'

// Top-bar dropdown: "Traditional way ▾" with its three sub menus (Master, Transactions, Reports).
// Closes on a click outside, on Escape, and after navigating.
export function TraditionalMenu() {
  const [open, setOpen] = useState(false)
  const box = useRef<HTMLDivElement>(null)
  const location = useLocation()
  const active = location.pathname.startsWith('/manual')

  useEffect(() => setOpen(false), [location.pathname])

  useEffect(() => {
    if (!open) return
    const onDown = (e: MouseEvent) => { if (!box.current?.contains(e.target as Node)) setOpen(false) }
    const onKey = (e: KeyboardEvent) => { if (e.key === 'Escape') setOpen(false) }
    document.addEventListener('mousedown', onDown)
    document.addEventListener('keydown', onKey)
    return () => {                                  // cleanup: remove listeners when closed or unmounted
      document.removeEventListener('mousedown', onDown)
      document.removeEventListener('keydown', onKey)
    }
  }, [open])

  return (
    <div className="menu-wrap" ref={box}>
      <button type="button" className={`menu-btn${active ? ' active' : ''}`} aria-expanded={open} aria-haspopup="true"
        onClick={() => setOpen((o) => !o)}>
        Traditional way ▾
      </button>
      {open && (
        <div className="menu-pop">
          {MANUAL_MENU.map((g) => (
            <nav key={g.group} aria-label={g.group} className={`grp grp-${g.group.toLowerCase()}`}>
              <h4>{g.group}</h4>
              {g.links.map((l) => <NavLink key={l.to} to={l.to}>{l.label}</NavLink>)}
            </nav>
          ))}
        </div>
      )}
    </div>
  )
}
