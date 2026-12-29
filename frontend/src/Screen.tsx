import type { ReactNode } from 'react'
import AppointmentList from './AppointmentList'
import AppointmentPage from './AppointmentPage'
import type { CurrentUser, Role } from './auth'
import BookAppointment from './BookAppointment'
import CatalogPage from './CatalogPage'
import ChoosePet from './ChoosePet'
import { medicationColumns, serviceColumns } from './catalogs'
import EmployeeList from './EmployeeList'
import EmployeePage from './EmployeePage'
import Home from './Home'
import Invoice from './Invoice'
import NewEmployee from './NewEmployee'
import NewOwner from './NewOwner'
import NewPet from './NewPet'
import OwnerList from './OwnerList'
import OwnerPage from './OwnerPage'
import PetPage from './PetPage'
import SearchPage from './SearchPage'
import { useHash } from './useHash'

type Context = { user: CurrentUser; id: number; onSessionEnded: () => void }

const admin: readonly Role[] = ['Administrator']
const staff: readonly Role[] = ['Administrator', 'Veterinarian']

// The first matching address wins; "(\d+)" is passed on as id.
const routes: [RegExp, readonly Role[], (context: Context) => ReactNode][] = [
  [/^(#\/?)?$/, staff, (c) => <Home user={c.user} />],
  [/^#\/appointments$/, staff, (c) => <AppointmentList role={c.user.role} onSessionEnded={c.onSessionEnded} />],
  [/^#\/appointments\/new$/, admin, (c) => <ChoosePet onSessionEnded={c.onSessionEnded} />],
  [
    /^#\/appointments\/(\d+)$/,
    staff,
    (c) => <AppointmentPage key={c.id} id={c.id} role={c.user.role} onSessionEnded={c.onSessionEnded} />,
  ],
  [
    /^#\/appointments\/(\d+)\/invoice$/,
    admin,
    (c) => <Invoice key={c.id} id={c.id} onSessionEnded={c.onSessionEnded} />,
  ],
  [/^#\/pets\/(\d+)\/book$/, admin, (c) => <BookAppointment petId={c.id} onSessionEnded={c.onSessionEnded} />],
  [
    /^#\/pets\/(\d+)$/,
    staff,
    (c) => <PetPage key={c.id} id={c.id} role={c.user.role} onSessionEnded={c.onSessionEnded} />,
  ],
  [/^#\/search$/, admin, (c) => <SearchPage onSessionEnded={c.onSessionEnded} />],
  [/^#\/owners$/, admin, (c) => <OwnerList onSessionEnded={c.onSessionEnded} />],
  [/^#\/owners\/new$/, admin, (c) => <NewOwner onSessionEnded={c.onSessionEnded} />],
  [/^#\/owners\/(\d+)$/, admin, (c) => <OwnerPage key={c.id} id={c.id} onSessionEnded={c.onSessionEnded} />],
  [/^#\/owners\/(\d+)\/new-pet$/, admin, (c) => <NewPet key={c.id} ownerId={c.id} onSessionEnded={c.onSessionEnded} />],
  [
    /^#\/services$/,
    admin,
    (c) => (
      <CatalogPage
        key="services"
        title="Services"
        url="/api/services"
        columns={serviceColumns}
        onSessionEnded={c.onSessionEnded}
      />
    ),
  ],
  [
    /^#\/medications$/,
    admin,
    (c) => (
      <CatalogPage
        key="medications"
        title="Medications"
        url="/api/medications"
        columns={medicationColumns}
        onSessionEnded={c.onSessionEnded}
      />
    ),
  ],
  [
    /^#\/employees$/,
    admin,
    (c) => <EmployeeList currentUserName={c.user.userName} onSessionEnded={c.onSessionEnded} />,
  ],
  [/^#\/employees\/new$/, admin, (c) => <NewEmployee onSessionEnded={c.onSessionEnded} />],
  [
    /^#\/employees\/(\d+)$/,
    admin,
    (c) => <EmployeePage key={c.id} id={c.id} currentUserName={c.user.userName} onSessionEnded={c.onSessionEnded} />,
  ],
]

/** Shows the screen named by the address after "#". The backend enforces who may use it. */
function Screen({ user, onSessionEnded }: { user: CurrentUser; onSessionEnded: () => void }) {
  const address = useHash()

  for (const [pattern, roles, render] of routes) {
    const match = pattern.exec(address)
    if (!match) continue
    if (!roles.includes(user.role)) return <p role="alert">You do not have access to this page.</p>
    return render({ user, id: Number(match[1]), onSessionEnded })
  }

  return null
}

export default Screen
