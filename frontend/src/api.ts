/** Sends a state-changing request with a CSRF token fetched for it, as tokens are tied to who is signed in. */
export async function send(method: 'POST' | 'PUT' | 'DELETE', url: string, body?: unknown): Promise<Response> {
  const tokenResponse = await fetch('/api/auth/csrf-token')
  if (!tokenResponse.ok) throw new Error('No CSRF token')
  const { token } = (await tokenResponse.json()) as { token: string }

  return fetch(url, {
    method,
    // The browser sets the type of a file upload itself.
    headers: {
      'X-CSRF-TOKEN': token,
      ...(body === undefined || body instanceof FormData ? {} : { 'Content-Type': 'application/json' }),
    },
    body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body),
  })
}

export type Result<T> = { status: 'ok'; data: T } | { status: 'signedOut' } | { status: 'refused'; messages: string[] }

const failed = 'The request failed. Try again.'

type Problem = { title?: string; errors?: Record<string, string[]> }

/** Turns a response into data, the end of the session, or the reasons shown to the user. */
export async function toResult<T>(request: Promise<Response>): Promise<Result<T>> {
  try {
    const response = await request

    if (response.status === 401) return { status: 'signedOut' }
    if (response.status === 403) return { status: 'refused', messages: ['You do not have access to this.'] }
    if (response.ok) return { status: 'ok', data: (response.status === 204 ? undefined : await response.json()) as T }

    const problem = (await response.json()) as Problem
    const messages = problem.errors ? Object.values(problem.errors).flat() : [problem.title ?? failed]
    return { status: 'refused', messages }
  } catch {
    return { status: 'refused', messages: [failed] }
  }
}
