import { ApiError } from '../api/client.ts'
import type { components } from '../api/generated.ts'

// authentication.md §11. The backend decides; this store only mirrors GET /api/v1/auth/me for the UI.
export type AuthState =
  'loading' | 'guest' | 'authenticated' | 'authenticatedUnverified' | 'expired'

export type AuthPlayer = {
  id: string
  displayName: string | null
  avatar: components['schemas']['PlayerAvatar']
  level: number
}

// "anonymous" (no session yet) is shown as guest: guest play never needs an account.
export type AuthStateResponse = {
  state: 'anonymous' | 'guest' | 'authenticated'
  player: AuthPlayer | null
  // Only after a login from a guest session (player-identity.md §4): Case C offer or Case D explanation.
  link?: GuestLinkOffer | null
}

export type GuestLinkOffer = {
  outcome: 'offer' | 'kept-separate'
  intentId: string | null
}

type Listener = (state: AuthState) => void

export function createAuthStore(loadState: () => Promise<AuthStateResponse>) {
  let state: AuthState = 'loading'
  let player: AuthPlayer | null = null
  const listeners = new Set<Listener>()

  function set(next: AuthState) {
    if (next === state) return
    state = next
    for (const listener of listeners) listener(state)
  }

  function apply(response: AuthStateResponse) {
    player = response.player
    set(response.state === 'authenticated' ? 'authenticated' : 'guest')
  }

  return {
    getState: () => state,
    getPlayer: () => player,
    subscribe(listener: Listener) {
      listeners.add(listener)
      return () => {
        listeners.delete(listener)
      }
    },
    // Called on app load and after sign-in, registration or sign-out. A 401 is never retried.
    async load() {
      try {
        apply(await loadState())
      } catch (failure) {
        if (failure instanceof ApiError && failure.status === 401) {
          player = null
          set('guest')
        } else throw failure
      }
    },
    // Login and registration responses already carry the new state.
    signedIn(response: AuthStateResponse) {
      apply(response)
    },
    signedOut() {
      player = null
      set('guest')
    },
    // A 401 after having been authenticated moves to expired exactly once; there is no automatic retry.
    unauthorized() {
      if (state === 'expired') return
      player = null
      set(
        state === 'authenticated' || state === 'authenticatedUnverified'
          ? 'expired'
          : 'guest',
      )
    },
  }
}
