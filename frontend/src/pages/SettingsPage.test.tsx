// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { afterEach, expect, test, vi } from 'vitest'
import { SettingsPage } from './SettingsPage.tsx'
import { preferences } from '../services/preferences.ts'
import * as auth from '../services/auth/auth.ts'

afterEach(() => {
  vi.restoreAllMocks()
  vi.unstubAllGlobals()
})

function show() {
  return render(
    <MemoryRouter>
      <SettingsPage />
    </MemoryRouter>,
  )
}

test('switches change preferences and guests get sign-up links', async () => {
  vi.spyOn(auth, 'useAuthState').mockReturnValue('guest')
  const set = vi.spyOn(preferences, 'set').mockResolvedValue()
  show()
  const warning = screen.getByRole('switch', { name: 'Low-time warning' })
  expect(warning).toBeChecked()
  await userEvent.setup().click(warning)
  expect(set).toHaveBeenCalledWith({ lowTimeWarning: false })
  expect(await screen.findByRole('status')).toHaveTextContent(
    'Saved on this device.',
  )
  expect(screen.getByRole('link', { name: 'Create account' })).toHaveAttribute(
    'href',
    '/account/register',
  )
  expect(screen.getByRole('link', { name: 'Privacy' })).toHaveAttribute(
    'href',
    '/privacy',
  )
  expect(screen.queryByRole('switch', { name: 'Music' })).toBeNull()
})

test('notification permission is requested only after the player turns it on', async () => {
  vi.spyOn(auth, 'useAuthState').mockReturnValue('authenticated')
  const requestPermission = vi.fn(async () => 'denied' as const)
  vi.stubGlobal('Notification', { permission: 'default', requestPermission })
  const set = vi.spyOn(preferences, 'set').mockResolvedValue()
  show()
  expect(requestPermission).not.toHaveBeenCalled()
  await userEvent
    .setup()
    .click(screen.getByRole('switch', { name: 'Match found' }))
  expect(requestPermission).toHaveBeenCalledOnce()
  expect(set).not.toHaveBeenCalled()
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Notifications are blocked',
  )
  // Signed-in players reach account actions through the account settings page.
  expect(
    screen.getByRole('link', { name: 'Data export and account deletion' }),
  ).toHaveAttribute('href', '/account/settings#account-privacy-title')
})

test('signed-in players can turn on the lobby invite notification; guests do not see it', async () => {
  vi.spyOn(auth, 'useAuthState').mockReturnValue('authenticated')
  const requestPermission = vi.fn(async () => 'granted' as const)
  vi.stubGlobal('Notification', { permission: 'default', requestPermission })
  const set = vi.spyOn(preferences, 'set').mockResolvedValue()
  const { unmount } = show()
  await userEvent
    .setup()
    .click(screen.getByRole('switch', { name: 'Lobby invite' }))
  expect(requestPermission).toHaveBeenCalledOnce()
  expect(set).toHaveBeenCalledWith({ inviteNotification: true })
  unmount()

  vi.spyOn(auth, 'useAuthState').mockReturnValue('guest')
  show()
  expect(screen.queryByRole('switch', { name: 'Lobby invite' })).toBeNull()
})
