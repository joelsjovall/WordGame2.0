import assert from 'node:assert/strict'
import { test } from 'vitest'
import {
  ApiError,
  apiErrorMessage,
  createApiClient,
} from '../src/services/api/client.ts'
import { createCategoriesApi } from '../src/services/api/categories.ts'
import { createGamesApi } from '../src/services/api/games.ts'

test('action errors preserve API titles and use safe contextual network fallbacks', () => {
  assert.equal(
    apiErrorMessage(
      new ApiError(409, { title: 'The turn changed.' }),
      'Try again.',
    ),
    'The turn changed.',
  )
  assert.equal(apiErrorMessage(new ApiError(404)), 'Request failed (404).')
  assert.equal(
    apiErrorMessage(new Error('Internal network details')),
    'Unable to reach the server. Please try again.',
  )
  assert.equal(
    apiErrorMessage(null, 'Unable to create the lobby. Please try again.'),
    'Unable to create the lobby. Please try again.',
  )
})

test('game state fallback includes credentials, disables caching, and preserves cancellation', async () => {
  const controller = new AbortController()
  const games = createGamesApi(
    createApiClient('', async (input, options) => {
      assert.equal(String(input), '/api/v1/games/game%2Fid/state')
      assert.equal(options?.credentials, 'include')
      assert.equal(options?.cache, 'no-store')
      assert.equal(options?.signal, controller.signal)
      return Response.json({ version: '8' })
    }),
  )
  assert.equal(
    (await games.getState('game/id', controller.signal)).version,
    '8',
  )
})

test('JSON requests join the configured base, preserve headers and serialize only provided bodies', async () => {
  let url: string | undefined
  let options: RequestInit | undefined
  const client = createApiClient(
    ' https://api.example/backend/ ',
    async (input, init) => {
      url = String(input)
      options = init
      return Response.json({ version: '4' })
    },
  )
  const result = await client.request<{ version: string }>(
    '/api/v1/games/id/actions',
    {
      method: 'POST',
      headers: { 'X-Test': 'value' },
      body: { type: 'callBluff', actionId: 'id', expectedVersion: '3' },
    },
  )
  assert.equal(url, 'https://api.example/backend/api/v1/games/id/actions')
  assert.equal(new Headers(options?.headers).get('Accept'), 'application/json')
  assert.equal(
    new Headers(options?.headers).get('Content-Type'),
    'application/json',
  )
  assert.equal(new Headers(options?.headers).get('X-Test'), 'value')
  assert.deepEqual(JSON.parse(String(options?.body)), {
    type: 'callBluff',
    actionId: 'id',
    expectedVersion: '3',
  })
  assert.deepEqual(result, { version: '4' })
})

test('bodyless requests use same-origin URLs and do not add a Content-Type header', async () => {
  const client = createApiClient('', async (input, init) => {
    assert.equal(String(input), '/api/v1/categories')
    assert.equal(new Headers(init?.headers).has('Content-Type'), false)
    assert.equal(init?.body, undefined)
    return Response.json({ items: [] })
  })
  assert.deepEqual(await client.request('/api/v1/categories'), { items: [] })
})

test('204 responses do not attempt JSON parsing', async () => {
  const client = createApiClient(
    '',
    async () => new Response(null, { status: 204 }),
  )
  assert.equal(await client.request<void>('/api/v1/test'), undefined)
})

test('Problem Details exposes HTTP status, validation errors and trace ID through one error type', async () => {
  const client = createApiClient('', async () =>
    Response.json(
      {
        title: 'Invalid request.',
        status: 400,
        traceId: 'trace-123',
        errors: { difficulty: ['Use easy, medium, or hard exactly once.'] },
      },
      { status: 400 },
    ),
  )
  await assert.rejects(
    client.request('/api/v1/categories?difficulty=bad'),
    (error: unknown) => {
      assert.ok(error instanceof ApiError)
      assert.equal(error.status, 400)
      assert.equal(error.message, 'Invalid request.')
      assert.equal(error.problem?.traceId, 'trace-123')
      assert.deepEqual(error.problem?.errors?.difficulty, [
        'Use easy, medium, or hard exactly once.',
      ])
      return true
    },
  )
})

test('non-JSON server failures use a safe fallback message', async () => {
  const client = createApiClient(
    '',
    async () => new Response('<html>proxy failure</html>', { status: 502 }),
  )
  await assert.rejects(
    client.request('/api/v1/categories'),
    (error: unknown) => {
      assert.ok(error instanceof ApiError)
      assert.equal(error.status, 502)
      assert.equal(error.message, 'Request failed (502).')
      assert.equal(error.problem, undefined)
      return true
    },
  )
})

test('malformed error properties are ignored and HTTP status remains authoritative', async () => {
  const client = createApiClient('', async () =>
    Response.json(
      {
        status: 'wrong',
        title: 123,
        traceId: { invalid: true },
        errors: { word: [42] },
      },
      { status: 503 },
    ),
  )
  await assert.rejects(
    client.request('/api/v1/categories'),
    (error: unknown) => {
      assert.ok(error instanceof ApiError)
      assert.equal(error.status, 503)
      assert.equal(error.problem, undefined)
      return true
    },
  )
})

test('network errors and aborts propagate without retries', async () => {
  for (const expected of [
    new TypeError('offline'),
    new DOMException('cancelled', 'AbortError'),
  ]) {
    let attempts = 0
    const client = createApiClient('', async () => {
      attempts++
      throw expected
    })
    await assert.rejects(
      client.request('/api/v1/categories'),
      (error: unknown) => error === expected,
    )
    assert.equal(attempts, 1)
  }
})

test('category wrappers use generated contracts, encode IDs, and forward cancellation', async () => {
  const urls: string[] = []
  const cancellation = new AbortController()
  const client = createApiClient('https://api.example', async (input, init) => {
    urls.push(String(input))
    assert.equal(init?.signal, cancellation.signal)
    return Response.json({ id: 'id', name: 'Name', difficulty: 'hard' })
  })
  const categories = createCategoriesApi(client)
  const category = await categories.get('id/with spaces', cancellation.signal)
  assert.equal(category.difficulty, 'hard')
  await categories.list('hard', cancellation.signal)
  assert.deepEqual(urls, [
    'https://api.example/api/v1/categories/id%2Fwith%20spaces',
    'https://api.example/api/v1/categories?difficulty=hard',
  ])
})

test('absolute and protocol-relative paths cannot override the configured origin', async () => {
  const client = createApiClient('https://api.example', async () => {
    assert.fail('Unsafe paths must fail before fetch.')
  })
  for (const path of [
    'https://other.example/path',
    '//other.example/path',
    '/\\other.example/path',
  ]) {
    await assert.rejects(client.request(path), TypeError)
  }
})

test('invalid successful JSON is a protocol error rather than a fabricated API result', async () => {
  const client = createApiClient(
    '',
    async () => new Response('not JSON', { status: 200 }),
  )
  await assert.rejects(client.request('/api/v1/categories'), SyntaxError)
})

test('unsafe requests send an antiforgery token fetched once with credentials', async () => {
  const calls: { url: string; method: string; token: string | null }[] = []
  const client = createApiClient('', async (input, init) => {
    const headers = new Headers(init?.headers)
    calls.push({
      url: String(input),
      method: init?.method ?? 'GET',
      token: headers.get('X-XSRF-TOKEN'),
    })
    if (String(input) === '/api/v1/antiforgery') {
      assert.equal(init?.credentials, 'include')
      assert.equal(init?.cache, 'no-store')
      return Response.json({ token: 'token-1' })
    }
    return Response.json({ ok: true })
  })
  await client.request('/api/v1/categories')
  await client.request('/api/v1/games/id/actions', { method: 'POST', body: {} })
  await client.request('/api/v1/lobbies/id/ready', { method: 'POST', body: {} })
  assert.deepEqual(calls, [
    { url: '/api/v1/categories', method: 'GET', token: null },
    { url: '/api/v1/antiforgery', method: 'GET', token: null },
    { url: '/api/v1/games/id/actions', method: 'POST', token: 'token-1' },
    { url: '/api/v1/lobbies/id/ready', method: 'POST', token: 'token-1' },
  ])
})

test('identity changes refresh the token and a rejected token is retried once without loops', async () => {
  let issued = 0
  const sent: string[] = []
  const client = createApiClient('', async (input, init) => {
    if (String(input) === '/api/v1/antiforgery')
      return Response.json({ token: `token-${++issued}` })
    const token = new Headers(init?.headers).get('X-XSRF-TOKEN') ?? ''
    sent.push(`${String(input)} ${token}`)
    if (String(input) === '/api/v1/always-rejected' || token === 'token-2')
      return Response.json(
        { title: 'Invalid or missing antiforgery token.', status: 400 },
        { status: 400 },
      )
    return Response.json({})
  })
  await client.request('/api/v1/guests', { method: 'POST', body: {} })
  // The guest sign-in invalidated token-1; token-2 is rejected, token-3 succeeds on the single retry.
  await client.request('/api/v1/lobbies', { method: 'POST', body: {} })
  await assert.rejects(
    client.request('/api/v1/always-rejected', { method: 'POST', body: {} }),
    (failure) => failure instanceof ApiError && failure.status === 400,
  )
  assert.deepEqual(sent, [
    '/api/v1/guests token-1',
    '/api/v1/lobbies token-2',
    '/api/v1/lobbies token-3',
    '/api/v1/always-rejected token-3',
    '/api/v1/always-rejected token-4',
  ])
})
