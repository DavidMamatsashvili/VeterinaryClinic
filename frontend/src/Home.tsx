import type { CurrentUser } from './auth'
import Icon from './Icon'
import { navigationItems } from './navigationItems'
import PageHeader from './PageHeader'

/** Shortcuts to the sections the role may open. */
function Home({ user }: { user: CurrentUser }) {
  return (
    <section className="page">
      <PageHeader title={`Welcome, ${user.fullName}`} />
      <ul className="shortcuts">
        {navigationItems
          .filter((item) => item.description && item.roles.includes(user.role))
          .map((item) => (
            <li key={item.href}>
              <a className="card shortcut" href={item.href}>
                <span className="shortcut-icon">{item.icon && <Icon name={item.icon} />}</span>
                <strong>{item.label}</strong>
                <span className="muted">{item.description}</span>
              </a>
            </li>
          ))}
      </ul>
    </section>
  )
}

export default Home
