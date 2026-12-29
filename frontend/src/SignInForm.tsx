import { useState, type SubmitEvent } from 'react'
import { signIn, type CurrentUser } from './auth'

const errors = {
  invalid: 'Invalid user name or password.',
  failed: 'Sign-in is not available. Try again.',
}

function SignInForm({ onSignedIn }: { onSignedIn: (user: CurrentUser) => void }) {
  const [userName, setUserName] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string>()
  const [submitting, setSubmitting] = useState(false)

  async function submit(event: SubmitEvent) {
    event.preventDefault()
    setError(undefined)
    setSubmitting(true)

    const result = await signIn(userName, password)

    if (result.status === 'signedIn') {
      onSignedIn(result.user)
      return
    }

    setPassword('')
    setError(errors[result.status])
    setSubmitting(false)
  }

  return (
    <form className="card sign-in" onSubmit={(event) => void submit(event)}>
      <h2>Sign in</h2>
      <p className="muted">Use your staff account to continue.</p>
      <label>
        User name
        <input
          name="userName"
          autoComplete="username"
          required
          maxLength={64}
          value={userName}
          onChange={(event) => setUserName(event.target.value)}
        />
      </label>
      <label>
        Password
        <input
          name="password"
          type="password"
          autoComplete="current-password"
          required
          maxLength={128}
          value={password}
          onChange={(event) => setPassword(event.target.value)}
        />
      </label>
      {error && <p role="alert">{error}</p>}
      <button type="submit" disabled={submitting}>
        Sign in
      </button>
    </form>
  )
}

export default SignInForm
