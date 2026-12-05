// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter, Route, Routes, useLocation } from 'react-router'
import { expect, test } from 'vitest'
import { HomePage } from './HomePage.tsx'

function Destination({ name }: { name: string }) {
  const { search } = useLocation()
  return (
    <h1>
      {name}
      {search}
    </h1>
  )
}

function renderHome() {
  render(
    <MemoryRouter>
      <Routes>
        <Route path="/" element={<HomePage />} />
        <Route
          path="/lobbies/new"
          element={<Destination name="Party setup" />}
        />
        <Route path="/online" element={<Destination name="Online" />} />
        <Route path="/daily" element={<Destination name="Daily" />} />
        <Route path="/join" element={<Destination name="Join" />} />
        <Route path="/profile" element={<Destination name="Profile" />} />
      </Routes>
    </MemoryRouter>,
  )
}

test.each([
  [/^Party Mode/, 'Party setup'],
  [/^Online 1 v 1/, 'Online'],
  [/^Daily/, 'Daily'],
  [/^Profile$/, 'Profile'],
])('%s navigates directly to its destination', async (label, destination) => {
  renderHome()
  await userEvent.setup().click(screen.getByRole('link', { name: label }))
  expect(screen.getByRole('heading', { name: destination })).toBeVisible()
})

test('mode buttons describe each mode and guests see the guest state', () => {
  renderHome()
  expect(screen.getByRole('heading', { name: 'WordGame 2.0' })).toBeVisible()
  expect(screen.getByText('Bid. Bluff. Prove it.')).toBeVisible()
  expect(screen.getByRole('link', { name: /^Party Mode/ })).toHaveTextContent(
    'Private lobby · 2–4 friends',
  )
  expect(screen.getByRole('link', { name: /Guest/ })).toHaveAttribute(
    'href',
    '/profile',
  )
  expect(screen.getByRole('link', { name: 'Sign up' })).toBeVisible()
  expect(screen.getByRole('link', { name: 'Settings' })).toHaveAttribute(
    'href',
    '/settings',
  )
  expect(screen.getByRole('navigation', { name: 'Main' })).toBeVisible()
  expect(screen.getByRole('button', { name: 'Rules' })).toBeVisible()
})

test('the lobby code field validates inline before opening the join form', async () => {
  renderHome()
  const user = userEvent.setup()
  const code = screen.getByLabelText('Got a lobby code?')
  await user.type(code, 'IO01')
  await user.click(screen.getByRole('button', { name: 'Join' }))
  expect(code).toHaveAttribute('aria-invalid', 'true')
  expect(code).toHaveAccessibleDescription(
    'Enter the 6-character code from your host.',
  )
  await user.clear(code)
  await user.type(code, 'k7qx2m')
  await user.keyboard('{Enter}')
  expect(
    screen.getByRole('heading', { name: 'Join?code=K7QX2M' }),
  ).toBeVisible()
})
