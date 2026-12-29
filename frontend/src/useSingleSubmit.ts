import { useRef } from 'react'

/** Lets one submission run at a time. Until it has finished, further ones are ignored and send nothing. */
export function useSingleSubmit() {
  // A ref, not state: a second event can arrive before React renders again.
  const pending = useRef(false)

  return async (submit: () => Promise<unknown>) => {
    if (pending.current) return
    pending.current = true
    try {
      await submit()
    } finally {
      pending.current = false
    }
  }
}
