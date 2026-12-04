import { useSyncExternalStore } from 'react'
import { accountsApi } from '../api/accounts.ts'
import { createAuthStore } from './authStore.ts'

// The app's single auth store. Route guards and prompts use it for UX only; the backend enforces access.
export const authStore = createAuthStore(() => accountsApi.authState())

export function useAuthState() {
  return useSyncExternalStore(authStore.subscribe, authStore.getState)
}
