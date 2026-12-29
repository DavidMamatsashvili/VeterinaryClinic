import { useEffect, useState } from 'react'
import type { Result } from './api'

/** Loads once per key, ending the session or showing the reasons when refused. */
export function useLoaded<T>(load: () => Promise<Result<T>>, key: string, onSessionEnded: () => void) {
  const [data, setData] = useState<T>()
  const [errors, setErrors] = useState<string[]>([])

  useEffect(() => {
    let current = true
    void load().then((result) => {
      if (!current) return
      if (result.status === 'signedOut') onSessionEnded()
      else if (result.status === 'refused') setErrors(result.messages)
      else {
        setErrors([])
        setData(result.data)
      }
    })
    return () => {
      current = false
    }
    // The key stands for what the load function reads.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key, onSessionEnded])

  return { data, setData, errors, setErrors }
}
