import assert from 'node:assert/strict'
import { test } from 'vitest'
import { safeReturnUrl } from '../src/services/auth/returnUrl.ts'

test('only local paths are accepted as return URLs (T18 open redirect)', () => {
  assert.equal(
    safeReturnUrl('/online?mode=ranked#top'),
    '/online?mode=ranked#top',
  )
  for (const unsafe of [
    null,
    '',
    'https://evil.example/',
    '//evil.example/path',
    '/' + String.fromCharCode(92) + 'evil.example',
    '\\evil.example',
    'javascript:alert(1)',
    ' /profile',
    '/\t/evil.example',
  ]) {
    assert.equal(safeReturnUrl(unsafe), '/profile', String(unsafe))
  }
  // Encoded characters stay part of a local path.
  assert.equal(safeReturnUrl('/%2F%2Fevil.example'), '/%2F%2Fevil.example')
})
