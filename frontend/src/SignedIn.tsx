import { useState } from 'react'
import { signOut, type CurrentUser } from './auth'
import Icon from './Icon'
import Navigation from './Navigation'
import Screen from './Screen'

function SignedIn({ user, onSignedOut }: { user: CurrentUser; onSignedOut: () => void }) {
  const [failed, setFailed] = useState(false)
  const [submitting, setSubmitting] = useState(false)

  async function handleSignOut() {
    setFailed(false)
    setSubmitting(true)

    if (await signOut()) {
      onSignedOut()
      return
    }

    setFailed(true)
    setSubmitting(false)
  }

  return (
    <div className="workspace">
      <aside className="sidebar">
        <Navigation role={user.role} />
        <div className="account">
          <p>
            Signed in as {user.fullName} ({user.role}).
          </p>
          {failed && <p role="alert">Sign-out failed. You are still signed in.</p>}
          <button type="button" disabled={submitting} onClick={() => void handleSignOut()}>
            <Icon name="signOut" />
            Sign out
          </button>
        </div>
      </aside>
      <main className="content">
        <Screen user={user} onSessionEnded={onSignedOut} />
      </main>
    </div>
  )
}

export default SignedIn
