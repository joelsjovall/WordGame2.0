// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { MemoryRouter } from 'react-router'
import { expect, test } from 'vitest'
import { PrivacyPage } from './PrivacyPage.tsx'

test('the privacy policy covers the required topics and links to settings', () => {
  render(
    <MemoryRouter>
      <PrivacyPage />
    </MemoryRouter>,
  )
  expect(
    screen.getByRole('heading', { name: 'Privacy policy', level: 1 }),
  ).toBeVisible()
  for (const topic of [
    'What we store and why',
    'How long we keep it',
    'Who processes it',
    'Cookies',
    'Your rights',
    'Contact',
  ]) {
    expect(screen.getByRole('heading', { name: topic })).toBeVisible()
  }
  expect(screen.getByText(/never ask for an email address/)).toBeVisible()
  expect(screen.getByText(/IMY/)).toBeVisible()
  expect(
    screen.getAllByRole('link', { name: 'account settings' })[0],
  ).toHaveAttribute('href', '/account/settings')
})
