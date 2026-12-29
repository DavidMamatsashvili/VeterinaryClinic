import { send } from './api'

export type Role ='Administrator' | 'Veterinarian'

export type CurrentUser = { userName: string; fullName: string; role: Role }

export type SessionState = { status: 'signedIn'; user: CurrentUser } | { status: 'signedOut' } | { status: 'unknown' }

export type SignInResult = { status: 'signedIn'; user: CurrentUser } | { status: 'invalid' } | { status: 'failed' }

// The session is an HttpOnly cookie that the browser sends by itself; no code here can read it.

export async function fetchSession(signal: AbortSignal): Promise<SessionState> {
  try {
    const response = await fetch('/api/auth/me', { signal })

    if (response.status === 401) return { status: 'signedOut' }
    if (!response.ok) return { status: 'unknown' }
    return { status: 'signedIn', user: (await response.json()) as CurrentUser }
  } catch {
    return { status: 'unknown' }
  }
}

export async function signIn(userName: string, password: string): Promise<SignInResult> {
  try {
    const response = await send('POST', '/api/auth/sign-in', { userName, password })

    if (response.status === 401) return { status: 'invalid' }
    if (!response.ok) return { status: 'failed' }
    return { status: 'signedIn', user: (await response.json()) as CurrentUser }
  } catch {
    return { status: 'failed' }
  }
}

/** Returns true only when the server confirms that there is no session any more. */
export async function signOut(): Promise<boolean> {
  try {
    const response = await send('POST', '/api/auth/sign-out')

    return response.ok || response.status === 401
  } catch {
    return false
  }
}
