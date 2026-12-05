// @vitest-environment jsdom
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { expect, test, vi } from 'vitest'
import { ApiError } from '../services/api/client.ts'
import { accountsApi } from '../services/api/accounts.ts'
import { guestsApi } from '../services/api/guests.ts'
import { authStore } from '../services/auth/auth.ts'
import { AccountAccessPage } from './AccountAccessPage.tsx'

const profile = {
  playerId: 'player-1',
  username: 'player_1',
  createdAt: '2026-12-01T10:00:00Z',
  recoveryVerified: false,
  recoveryCodesExpireAt: '2026-12-31T10:00:00Z',
}
const recoveryCode = 'A'.repeat(40)

const signedIn = {
  state: 'authenticated' as const,
  player: {
    id: 'player-1',
    displayName: 'Player One',
    avatar: {
      skin: '#F2B48C',
      hair: '#5B3A29',
      shirt: '#FF5D8F',
      hairStyle: 'short',
      hat: 'none',
    },
    level: 1,
  },
}

test('registering keeps guest progress and requires a saved code to verify recovery', async () => {
  const user = userEvent.setup()
  vi.spyOn(authStore, 'load').mockResolvedValue()
  const guest = vi
    .spyOn(guestsApi, 'ensure')
    .mockResolvedValue({ playerId: 'player-1' })
  const register = vi.spyOn(accountsApi, 'register').mockResolvedValue({
    ...profile,
    recoveryCodes: [recoveryCode, 'B'.repeat(40)],
    displayName: 'Player One',
  })
  const verify = vi.spyOn(accountsApi, 'verifyRecovery').mockResolvedValue({
    ...profile,
    recoveryVerified: true,
  })

  render(
    <MemoryRouter>
      <AccountAccessPage mode="register" />
    </MemoryRouter>,
  )
  await user.type(screen.getByRole('textbox', { name: 'Username' }), 'player_1')
  await user.type(
    screen.getByRole('textbox', { name: 'Display name' }),
    'Player One',
  )
  const password = screen.getByLabelText('Password')
  expect(password).toHaveAttribute('autocomplete', 'new-password')
  expect(password).toHaveAttribute('minlength', '15')
  expect(screen.getByText(/At least 15 characters/)).toBeVisible()
  await user.type(password, 'secure-password-123')
  await user.click(screen.getByRole('button', { name: 'Show password' }))
  expect(password).toHaveAttribute('type', 'text')
  const keep = screen.getByRole('checkbox', { name: /Keep my guest progress/ })
  expect(keep).toBeChecked()
  await user.click(keep)
  expect(screen.getByRole('button', { name: 'Create account' })).toBeDisabled()
  expect(register).not.toHaveBeenCalled()
  await user.click(keep)
  await user.click(screen.getByRole('button', { name: 'Create account' }))

  expect(await screen.findByText(recoveryCode)).toBeVisible()
  expect(screen.queryByRole('link', { name: 'Open your profile' })).toBeNull()
  expect(guest).toHaveBeenCalledOnce()
  expect(register).toHaveBeenCalledWith({
    username: 'player_1',
    displayName: 'Player One',
    password: 'secure-password-123',
    confirmLinkGuestHistory: true,
  })

  await user.type(
    screen.getByRole('textbox', { name: 'One saved recovery code' }),
    recoveryCode.toLowerCase(),
  )
  await user.click(screen.getByRole('button', { name: 'Verify recovery code' }))

  expect(
    await screen.findByRole('link', { name: 'Open your profile' }),
  ).toBeVisible()
  expect(screen.queryByText(recoveryCode)).toBeNull()
  expect(verify).toHaveBeenCalledWith(recoveryCode.toLowerCase())
})

test('login requires explicit confirmation before ending a separate guest session', async () => {
  const user = userEvent.setup()
  const login = vi
    .spyOn(accountsApi, 'login')
    .mockRejectedValueOnce(
      new ApiError(409, { title: 'Guest confirmation required' }),
    )
    .mockResolvedValue(signedIn)

  render(
    <MemoryRouter
      initialEntries={['/account/login?returnUrl=https%3A%2F%2Fevil.example']}
    >
      <Routes>
        <Route
          path="/account/login"
          element={<AccountAccessPage mode="login" />}
        />
        <Route path="/profile" element={<h1>Signed in profile</h1>} />
      </Routes>
    </MemoryRouter>,
  )
  await user.type(screen.getByRole('textbox', { name: 'Username' }), 'player_1')
  expect(screen.getByLabelText('Password')).toHaveAttribute(
    'autocomplete',
    'current-password',
  )
  await user.type(screen.getByLabelText('Password'), 'secure-password-123')
  await user.click(screen.getByRole('checkbox', { name: /Remember me/ }))
  await user.click(screen.getByRole('button', { name: 'Log in' }))

  expect(
    await screen.findByText(/Logging in will end this guest session/),
  ).toBeVisible()
  expect(screen.getByRole('button', { name: 'Log in' })).toBeDisabled()
  expect(login).toHaveBeenCalledWith({
    username: 'player_1',
    password: 'secure-password-123',
    rememberMe: true,
    confirmDiscardGuestHistory: false,
  })

  await user.click(
    screen.getByRole('checkbox', { name: /guest session will end/ }),
  )
  await user.click(screen.getByRole('button', { name: 'Log in' }))

  await waitFor(() =>
    expect(login).toHaveBeenLastCalledWith({
      username: 'player_1',
      password: 'secure-password-123',
      rememberMe: true,
      confirmDiscardGuestHistory: true,
    }),
  )
  expect(
    await screen.findByRole('heading', { name: 'Signed in profile' }),
  ).toBeVisible()
  expect(authStore.getState()).toBe('authenticated')
})

test('a local return URL is honoured after login and guests can keep playing', async () => {
  const user = userEvent.setup()
  vi.spyOn(accountsApi, 'login').mockResolvedValue(signedIn)
  render(
    <MemoryRouter initialEntries={['/account/login?returnUrl=%2Fonline']}>
      <Routes>
        <Route
          path="/account/login"
          element={<AccountAccessPage mode="login" />}
        />
        <Route path="/online" element={<h1>Online mode</h1>} />
      </Routes>
    </MemoryRouter>,
  )
  expect(screen.getByRole('link', { name: 'Play as guest' })).toHaveAttribute(
    'href',
    '/',
  )
  await user.type(screen.getByRole('textbox', { name: 'Username' }), 'player_1')
  await user.type(screen.getByLabelText('Password'), 'secure-password-123')
  await user.click(screen.getByRole('button', { name: 'Log in' }))
  expect(
    await screen.findByRole('heading', { name: 'Online mode' }),
  ).toBeVisible()
})

test('server validation errors are announced', async () => {
  const user = userEvent.setup()
  vi.spyOn(guestsApi, 'ensure').mockResolvedValue({ playerId: 'player-1' })
  vi.spyOn(accountsApi, 'register').mockRejectedValue(
    new ApiError(409, {
      title: 'That display name is taken. Choose another one.',
    }),
  )
  render(
    <MemoryRouter>
      <AccountAccessPage mode="register" />
    </MemoryRouter>,
  )
  await user.type(screen.getByRole('textbox', { name: 'Username' }), 'player_1')
  await user.type(
    screen.getByRole('textbox', { name: 'Display name' }),
    'Taken',
  )
  await user.type(screen.getByLabelText('Password'), 'secure-password-123')
  await user.click(screen.getByRole('button', { name: 'Create account' }))
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'That display name is taken.',
  )
})

test('a login with guest progress asks before linking instead of navigating away', async () => {
  const user = userEvent.setup()
  vi.spyOn(accountsApi, 'login').mockResolvedValue({
    ...signedIn,
    link: { outcome: 'offer', intentId: 'intent-1' },
  })
  render(
    <MemoryRouter initialEntries={['/account/login']}>
      <Routes>
        <Route
          path="/account/login"
          element={<AccountAccessPage mode="login" />}
        />
        <Route path="/profile" element={<h1>Signed in profile</h1>} />
      </Routes>
    </MemoryRouter>,
  )
  await user.type(screen.getByRole('textbox', { name: 'Username' }), 'player_1')
  await user.type(screen.getByLabelText('Password'), 'secure-password-123')
  await user.click(screen.getByRole('button', { name: 'Log in' }))
  expect(
    await screen.findByRole('heading', { name: 'Keep your guest progress?' }),
  ).toBeVisible()
  await user.click(screen.getByRole('button', { name: 'Not now' }))
  await user.click(screen.getByRole('button', { name: 'Continue' }))
  expect(
    await screen.findByRole('heading', { name: 'Signed in profile' }),
  ).toBeVisible()
})
