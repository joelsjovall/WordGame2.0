import { expect, test } from 'vitest'
import { safeReturnUrl } from './returnUrl.ts'

// T18 open redirect: only same-origin paths survive.
test.each([
  ['/profile?tab=party#top', '/profile?tab=party#top'],
  ['/lobbies/abc', '/lobbies/abc'],
])('keeps the local path %s', (value, expected) => {
  expect(safeReturnUrl(value)).toBe(expected)
})

test.each([
  null,
  '',
  'https://evil.example',
  '//evil.example/path',
  '/\\evil.example',
  '\\\\evil.example',
  'javascript:alert(1)',
  '/%0d%0aLocation: https://evil.example'.replace('%0d%0a', '\r\n'),
  ' /profile',
])('rejects %s', (value) => {
  expect(safeReturnUrl(value)).toBe('/profile')
})
