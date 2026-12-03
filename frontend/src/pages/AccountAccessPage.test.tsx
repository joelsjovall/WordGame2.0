// @vitest-environment jsdom
import { render, screen, waitFor } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes } from 'react-router'
import { expect, test, vi } from 'vitest'
import { ApiError } from '../services/api/client.ts'
import { accountsApi } from '../services/api/accounts.ts'
import { guestsApi } from '../services/api/guests.ts'
import { AccountAccessPage } from './AccountAccessPage.tsx'

const profile = {
  playerId: 'player-1',
  username: 'player_1',
  createdAt: '2026-12-01T10:00:00Z',
  recoveryVerified: false,
  recoveryCodesExpireAt: '2026-12-31T10:00:00Z',
}
const recoveryCode = 'A'.repeat(40)

test('registering links the guest and requires a saved code to verify recovery', async () => {
  const user = userEvent.setup()
  const guest = vi
    .spyOn(guestsApi, 'ensure')
    .mockResolvedValue({ playerId: 'player-1' })
  const register = vi.spyOn(accountsApi, 'register').mockResolvedValue({
    ...profile,
    recoveryCodes: [recoveryCode, 'B'.repeat(40)],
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
  await user.type(screen.getByLabelText('Password'), 'secure-password-123')
  expect(screen.getByRole('button', { name: 'Create account' })).toBeDisabled()
  expect(register).not.toHaveBeenCalled()
  await user.click(
    screen.getByRole('checkbox', { name: /link this guest identity/ }),
  )
  await user.click(screen.getByRole('button', { name: 'Create account' }))

  expect(await screen.findByText(recoveryCode)).toBeVisible()
  expect(screen.queryByRole('link', { name: 'Open your profile' })).toBeNull()
  expect(guest).toHaveBeenCalledOnce()
  expect(register).toHaveBeenCalledWith('player_1', 'secure-password-123', true)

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
    .mockResolvedValue({ ...profile, recoveryVerified: true })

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
    await screen.findByText(/Logging in will end this guest session/),
  ).toBeVisible()
  expect(screen.getByRole('button', { name: 'Log in' })).toBeDisabled()
  expect(login).toHaveBeenCalledWith('player_1', 'secure-password-123', false)

  await user.click(
    screen.getByRole('checkbox', { name: /guest session will end/ }),
  )
  await user.click(screen.getByRole('button', { name: 'Log in' }))

  await waitFor(() =>
    expect(login).toHaveBeenCalledWith('player_1', 'secure-password-123', true),
  )
  expect(
    await screen.findByRole('heading', { name: 'Signed in profile' }),
  ).toBeVisible()
})
