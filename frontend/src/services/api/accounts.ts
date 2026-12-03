import { apiClient } from './client.ts'
import type { components } from './generated.ts'

export type AccountProfile = {
  playerId: string
  username: string
  createdAt: string
  recoveryVerified: boolean
  recoveryCodesExpireAt: string | null
}

export type AccountRegistration = Omit<
  AccountProfile,
  'recoveryCodesExpireAt'
> & {
  recoveryCodes: string[]
  recoveryCodesExpireAt: string | null
}

export type OnlineStatistics = components['schemas']['OnlineStatisticsResponse']
export type OnlineHistoryMatch =
  components['schemas']['OnlineHistoryMatchResponse']
export type OnlineHistoryPage = {
  items: OnlineHistoryMatch[]
  nextOffset: number | null
}

const options = { credentials: 'include' as const, cache: 'no-store' as const }

export const accountsApi = {
  register(
    username: string,
    password: string,
    confirmLinkGuestHistory: boolean,
  ): Promise<AccountRegistration> {
    return apiClient.request('/api/v1/accounts/register', {
      ...options,
      method: 'POST',
      body: { username, password, confirmLinkGuestHistory },
    })
  },
  login(
    username: string,
    password: string,
    confirmDiscardGuestHistory = false,
  ): Promise<AccountProfile> {
    return apiClient.request('/api/v1/accounts/login', {
      ...options,
      method: 'POST',
      body: { username, password, confirmDiscardGuestHistory },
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
  statistics(signal?: AbortSignal): Promise<OnlineStatistics> {
    return apiClient.request('/api/v1/players/me/statistics', {
      ...options,
      ...(signal ? { signal } : {}),
    })
  },
  history(offset = 0, signal?: AbortSignal): Promise<OnlineHistoryPage> {
    return apiClient.request(
      `/api/v1/players/me/history?offset=${offset}&limit=20`,
      {
        ...options,
        ...(signal ? { signal } : {}),
      },
    )
  },
  exportData(): Promise<unknown> {
    return apiClient.request('/api/v1/accounts/me/export', options)
  },
  delete(password: string): Promise<void> {
    return apiClient.request('/api/v1/accounts/me', {
      ...options,
      method: 'DELETE',
      body: { password, confirmation: 'DELETE' },
    })
  },
}
