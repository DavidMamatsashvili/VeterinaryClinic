import type { Role } from './auth'
import Icon from './Icon'
import { navigationItems, type NavigationItem } from './navigationItems'
import { useHash } from './useHash'

const isCurrent = (href: string, hash: string) =>
  href === '#/' ? ['', '#', '#/'].includes(hash) : hash === href || hash.startsWith(`${href}/`)

function Navigation({ role, items = navigationItems }: { role: Role; items?: readonly NavigationItem[] }) {
  const hash = useHash()

  return (
    <nav aria-label="Main">
      <ul>
        {items
          .filter((item) => item.roles.includes(role))
          .map((item) => (
            <li key={item.href}>
              <a href={item.href} aria-current={isCurrent(item.href, hash) ? 'page' : undefined}>
                {item.icon && <Icon name={item.icon} />}
                {item.label}
              </a>
            </li>
          ))}
      </ul>
    </nav>
  )
}

export default Navigation
