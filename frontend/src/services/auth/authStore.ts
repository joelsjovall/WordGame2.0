import { ApiError } from '../api/client.ts'

// authentication.md §11. The backend decides; this store only mirrors GET /api/v1/accounts/me for the UI.
export type AuthState =
  'loading' | 'guest' | 'authenticated' | 'authenticatedUnverified' | 'expired'

type Listener = (state: AuthState) => void

export function createAuthStore(loadAccount: () => Promise<unknown>) {
  let state: AuthState = 'loading'
  const listeners = new Set<Listener>()

  function set(next: AuthState) {
    if (next === state) return
    state = next
    for (const listener of listeners) listener(state)
  }

  return {
    getState: () => state,
    subscribe(listener: Listener) {
      listeners.add(listener)
      return () => {
        listeners.delete(listener)
      }
    },
    // Called once on app load. A 401 means "no account session", never a reason to retry.
    async load() {
      try {
        await loadAccount()
        set('authenticated')
      } catch (failure) {
        if (failure instanceof ApiError && failure.status === 401) set('guest')
        else throw failure
      }
    },
    // A 401 after having been authenticated moves to expired exactly once; there is no automatic retry.
    unauthorized() {
      if (state === 'expired') return
      set(
        state === 'authenticated' || state === 'authenticatedUnverified'
          ? 'expired'
          : 'guest',
      )
    },
  }
}
