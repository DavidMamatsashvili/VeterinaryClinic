import type { Role } from './auth'
import type { IconName } from './Icon'

export type NavigationItem = {
  label: string
  href: string
  roles: readonly Role[]
  icon?: IconName
  description?: string
}

// Each screen is added here by the increment that builds it, with the roles that may open it.
// Hiding an item is a convenience only; the backend enforces access.
export const navigationItems: readonly NavigationItem[] = [
  { label: 'Home', href: '#/', roles: ['Administrator', 'Veterinarian'], icon: 'home' },
  {
    label: 'Appointments',
    href: '#/appointments',
    roles: ['Administrator', 'Veterinarian'],
    icon: 'calendar',
    description: 'Visits, their status and records',
  },
  {
    label: 'Search',
    href: '#/search',
    roles: ['Administrator'],
    icon: 'search',
    description: 'Find an owner or a pet',
  },
  { label: 'Owners', href: '#/owners', roles: ['Administrator'], icon: 'owners', description: 'Owners and their pets' },
  {
    label: 'Services',
    href: '#/services',
    roles: ['Administrator'],
    icon: 'services',
    description: 'Priced services and vaccinations',
  },
  {
    label: 'Medications',
    href: '#/medications',
    roles: ['Administrator'],
    icon: 'medications',
    description: 'Medication catalog and prices',
  },
  {
    label: 'Employees',
    href: '#/employees',
    roles: ['Administrator'],
    icon: 'employees',
    description: 'Staff and sign-in accounts',
  },
]
