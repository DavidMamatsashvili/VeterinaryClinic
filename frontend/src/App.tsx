import { useCallback, useEffect, useState } from 'react'
import { fetchSession, type SessionState } from './auth'
import { fetchHealth, type Health } from './health'
import Icon from './Icon'
import SignedIn from './SignedIn'
import SignInForm from './SignInForm'

const messages: Record<Health | 'checking', string> = {
  checking: 'Checking the backend...',
  healthy: 'Backend and database are healthy.',
  unhealthy: 'Backend is running, but the database is unreachable.',
  unreachable: 'Backend is unreachable.',
}

function App() {
  const [health, setHealth] = useState<Health | 'checking'>('checking')
  const [session, setSession] = useState<SessionState | { status: 'checking' }>({ status: 'checking' })

  // Stable, so that screens do not reload their data each time this component renders.
  const endSession = useCallback(() => setSession({ status: 'signedOut' }), [])

  useEffect(() => {
    const controller = new AbortController()

    void fetchHealth(controller.signal).then((result) => {
      if (!controller.signal.aborted) setHealth(result)
    })
    void fetchSession(controller.signal).then((result) => {
      if (!controller.signal.aborted) setSession(result)
    })

    return () => controller.abort()
  }, [])

  return (
    <div className={session.status === 'signedIn' ? 'app' : 'app app--auth'}>
      <header className="app-bar">
        <span className="logo">
          <Icon name="paw" />
        </span>
        <h1>Veterinary Clinic</h1>
        <p role="status" className="health" data-health={health}>
          {messages[health]}
        </p>
      </header>
      {session.status === 'signedIn' && <SignedIn user={session.user} onSignedOut={endSession} />}
      {session.status !== 'signedIn' && (
        <main className="auth">
          {session.status === 'unknown' && <p role="alert">Could not check whether you are signed in.</p>}
          {(session.status === 'signedOut' || session.status === 'unknown') && (
            <SignInForm onSignedIn={(user) => setSession({ status: 'signedIn', user })} />
          )}
        </main>
      )}
    </div>
  )
}

export default App
