import { cleanup, render, screen } from '@testing-library/react'
import { afterEach, expect, it } from 'vitest'
import type { Role } from './auth'
import Navigation from './Navigation'
import type { NavigationItem } from './navigationItems'

const items: NavigationItem[] = [
  { label: 'Shared', href: '/shared', roles: ['Administrator', 'Veterinarian'] },
  { label: 'For administrators', href: '/admin', roles: ['Administrator'] },
  { label: 'For veterinarians', href: '/vet', roles: ['Veterinarian'] },
]

afterEach(cleanup)

it.each<{ role: Role; labels: string[] }>([
  { role: 'Administrator', labels: ['Shared', 'For administrators'] },
  { role: 'Veterinarian', labels: ['Shared', 'For veterinarians'] },
])('shows a $role only the items for that role', ({ role, labels }) => {
  render(<Navigation role={role} items={items} />)

  expect(screen.getAllByRole('link').map((link) => link.textContent)).toEqual(labels)
})

it.each<Role>(['Administrator', 'Veterinarian'])('shows Home to a %s', (role) => {
  render(<Navigation role={role} />)

  expect(screen.getByRole('link', { name: 'Home' })).toBeDefined()
})
