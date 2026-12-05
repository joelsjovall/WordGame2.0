import { apiClient } from './client.ts'
import type { components } from './generated.ts'
import type { AuthStateResponse } from '../auth/authStore.ts'

export type AccountProfile = {
  playerId: string
  username: string
  createdAt: string
  recoveryVerified: boolean
  recoveryCodesExpireAt: string | null
  displayName?: string | null
}

export type AccountRegistration = Omit<
  AccountProfile,
  'recoveryCodesExpireAt'
> & {
  recoveryCodes: string[]
  recoveryCodesExpireAt: string | null
  displayName: string
}

export type OnlineStatistics = components['schemas']['OnlineStatisticsResponse']

export type AccountSession = {
  id: string
  deviceLabel: string | null
  createdAt: string
  lastSeenAt: string
  current: boolean
}

const options = { credentials: 'include' as const, cache: 'no-store' as const }

export const accountsApi = {
  register(details: {
    username: string
    displayName: string
    password: string
    confirmLinkGuestHistory: boolean
  }): Promise<AccountRegistration> {
    return apiClient.request('/api/v1/accounts/register', {
      ...options,
      method: 'POST',
      body: details,
    })
  },
  login(details: {
    username: string
    password: string
    rememberMe: boolean
    confirmDiscardGuestHistory: boolean
  }): Promise<AuthStateResponse> {
    return apiClient.request('/api/v1/accounts/login', {
      ...options,
      method: 'POST',
      body: details,
    })
  },
  // GET /api/v1/auth/me: the only source of the frontend's authentication state.
  authState(signal?: AbortSignal): Promise<AuthStateResponse> {
    return apiClient.request('/api/v1/auth/me', {
      ...options,
      ...(signal ? { signal } : {}),
    })
  },
  // Case C: confirms the server-issued offer from the login that proved control of the guest.
  linkGuest(intentId: string): Promise<AuthStateResponse> {
    return apiClient.request('/api/v1/accounts/link-guest', {
      ...options,
      method: 'POST',
      body: { intentId, confirm: true },
    })
  },
  reauthenticate(password: string): Promise<AuthStateResponse> {
    return apiClient.request('/api/v1/accounts/reauthenticate', {
      ...options,
      method: 'POST',
      body: { password },
    })
  },
  verifyRecovery(code: string): Promise<AccountProfile> {
    return apiClient.request('/api/v1/accounts/recovery/verify', {
      ...options,
      method: 'POST',
      body: { code },
    })
  },
  rotateRecovery(password: string): Promise<{
    recoveryCodes: string[]
    recoveryCodesExpireAt: string | null
  }> {
    return apiClient.request('/api/v1/accounts/recovery/rotate', {
      ...options,
      method: 'POST',
      body: { password },
    })
  },
  changePassword(currentPassword: string, newPassword: string): Promise<void> {
    return apiClient.request('/api/v1/accounts/password', {
      ...options,
      method: 'POST',
      body: { currentPassword, newPassword },
    })
  },
  current(signal?: AbortSignal): Promise<AccountProfile> {
    return apiClient.request('/api/v1/accounts/me', {
      ...options,
      ...(signal ? { signal } : {}),
    })
  },
  logout(): Promise<void> {
    return apiClient.request('/api/v1/accounts/logout', {
      ...options,
      method: 'POST',
      body: {},
    })
  },
  logoutAll(password: string): Promise<void> {
    return apiClient.request('/api/v1/accounts/logout-all', {
      ...options,
      method: 'POST',
      body: { password },
    })
  },
  async recover(
    username: string,
    recoveryCode: string,
    newPassword: string,
  ): Promise<void> {
    const grant = await apiClient.request<{ recoveryToken: string }>(
      '/api/v1/accounts/recovery/start',
      { ...options, method: 'POST', body: { username, recoveryCode } },
    )
    return apiClient.request('/api/v1/accounts/recover', {
      ...options,
      method: 'POST',
      body: { recoveryToken: grant.recoveryToken, newPassword },
    })
  },
  rename(username: string, currentPassword: string): Promise<AccountProfile> {
    return apiClient.request('/api/v1/accounts/me', {
      ...options,
      method: 'PATCH',
      body: { username, currentPassword },
    })
  },
  sessions(signal?: AbortSignal): Promise<AccountSession[]> {
    return apiClient.request('/api/v1/accounts/me/sessions', {
      ...options,
      ...(signal ? { signal } : {}),
    })
  },
  revokeSession(id: string): Promise<void> {
    return apiClient.request(
      `/api/v1/accounts/me/sessions/${encodeURIComponent(id)}`,
      { ...options, method: 'DELETE' },
    )
  },
  // POST: the server requires a recent sign-in or the current password (privacy.md §5).
  exportData(password: string): Promise<unknown> {
    return apiClient.request('/api/v1/accounts/me/export', {
      ...options,
      method: 'POST',
      body: { password },
    })
  },
  delete(password: string): Promise<void> {
    return apiClient.request('/api/v1/accounts/me', {
      ...options,
      method: 'DELETE',
      body: { password, confirmation: 'DELETE' },
    })
  },
}
