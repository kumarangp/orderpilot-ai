import type { ReactNode } from 'react'

export function PageHead({ group, title, sub, actions }: { group: string; title: string; sub?: string; actions?: ReactNode }) {
  return (
    <div className="page-head">
      <div>
        <div className="crumb">Traditional way › {group}</div>
        <h1>{title}</h1>
        {sub && <p className="sub">{sub}</p>}
      </div>
      {actions && <div className="row-actions">{actions}</div>}
    </div>
  )
}
