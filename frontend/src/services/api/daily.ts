import { apiClient } from './client.ts'
import { guestsApi } from './guests.ts'
import type { components } from './generated.ts'

export type DailyChallenge = components['schemas']['DailyChallengeResponse']

export const dailyApi = {
  async get(): Promise<DailyChallenge> {
    await guestsApi.ensure()
    return apiClient.request('/api/v1/daily', {
      credentials: 'include',
      cache: 'no-store',
    })
  },
  async start(): Promise<DailyChallenge> {
    await guestsApi.ensure()
    return apiClient.request('/api/v1/daily/start', {
      method: 'POST',
      credentials: 'include',
      body: {},
    })
  },
  async submit(word: string): Promise<DailyChallenge> {
    return apiClient.request('/api/v1/daily/words', {
      method: 'POST',
      credentials: 'include',
      body: { word },
    })
  },
}
