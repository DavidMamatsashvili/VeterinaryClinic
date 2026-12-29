import type { ReactNode } from 'react'

type Props = { title: string; back?: { href: string; label: string }; children?: ReactNode }

/** The title of a screen, with the way back and its main actions. */
function PageHeader({ title, back, children }: Props) {
  return (
    <header className="page-header">
      <div>
        {back && (
          <a className="back-link" href={back.href}>
            {back.label}
          </a>
        )}
        <h2>{title}</h2>
      </div>
      {children && <div className="actions">{children}</div>}
    </header>
  )
}

export default PageHeader
