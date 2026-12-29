export type Health = 'healthy' | 'unhealthy' | 'unreachable'

export async function fetchHealth(signal: AbortSignal): Promise<Health> {
  try {
    const response = await fetch('/api/health', { signal })
    const body = await response.text()

    if (response.ok && body === 'Healthy') return 'healthy'
    if (response.status === 503 && body === 'Unhealthy') return 'unhealthy'
    return 'unreachable'
  } catch {
    return 'unreachable'
  }
}
