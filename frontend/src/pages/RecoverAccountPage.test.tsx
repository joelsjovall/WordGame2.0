// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { expect, test, vi } from 'vitest'
import { accountsApi } from '../services/api/accounts.ts'
import { RecoverAccountPage } from './RecoverAccountPage.tsx'

test('recovery response does not claim an invalid code definitely changed the password', async () => {
  const user = userEvent.setup()
  const recover = vi.spyOn(accountsApi, 'recover').mockResolvedValue()

  render(
    <MemoryRouter>
      <RecoverAccountPage />
    </MemoryRouter>,
  )
  await user.type(screen.getByRole('textbox', { name: 'Username' }), 'player_1')
  await user.type(
    screen.getByRole('textbox', { name: 'Recovery code' }),
    'invalid-code',
  )
  await user.type(
    screen.getByLabelText('New password'),
    'replacement-password-123',
  )
  await user.click(screen.getByRole('button', { name: 'Recover account' }))

  expect(
    await screen.findByRole('heading', { name: 'Recovery request received' }),
  ).toBeVisible()
  expect(
    screen.getByText(/If the details were valid, your password was updated/),
  ).toBeVisible()
  expect(screen.queryByText(/^Password updated$/)).toBeNull()
  expect(recover).toHaveBeenCalledWith(
    'player_1',
    'invalid-code',
    'replacement-password-123',
  )
  await user.click(screen.getByRole('button', { name: 'Try another code' }))
  expect(screen.getByRole('button', { name: 'Recover account' })).toBeVisible()
})
