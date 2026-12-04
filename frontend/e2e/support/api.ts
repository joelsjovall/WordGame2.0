import type { APIRequestContext } from '@playwright/test'
import { backendUrl } from './environment.ts'

// Direct API writes need an antiforgery token bound to the current identity, like the app's API client.
export async function antiforgeryHeaders(request: APIRequestContext) {
  const response = await request.get(backendUrl + '/api/v1/antiforgery')
  const { token } = (await response.json()) as { token: string }
  return { 'X-XSRF-TOKEN': token }
}

export async function apiWrite(
  request: APIRequestContext,
  method: 'post' | 'delete',
  url: string,
  data?: unknown,
) {
  return request[method](url, {
    data,
    headers: await antiforgeryHeaders(request),
  })
}
