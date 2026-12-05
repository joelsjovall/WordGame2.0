import { useEffect, useState } from 'react'

// Milliseconds left until a server deadline, measured from the server's own clock reading.
export function useServerRemaining(deadline: string, serverTime: string) {
  const [remaining, setRemaining] = useState(() =>
    Math.max(0, Date.parse(deadline) - Date.parse(serverTime)),
  )
  useEffect(() => {
    const initial = Math.max(0, Date.parse(deadline) - Date.parse(serverTime))
    const received = performance.now()
    const timer = setInterval(
      () => setRemaining(Math.max(0, initial - (performance.now() - received))),
      200,
    )
    return () => clearInterval(timer)
  }, [deadline, serverTime])
  return remaining
}
