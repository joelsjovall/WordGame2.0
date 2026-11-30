// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { MemoryRouter } from 'react-router'
import { expect, test, vi } from 'vitest'
import { dailyApi } from '../services/api/daily.ts'
import { DailyChallengePage } from './DailyChallengePage.tsx'

test('daily challenge starts once and shows the shared target', async () => {
  const preview = {
    day: '2026-11-30',
    categoryId: 'months',
    categoryName: 'Months',
    target: 5,
    serverTime: new Date().toISOString(),
    deadline: null,
    accepted: 0,
    finished: false,
    words: [],
  }
  vi.spyOn(dailyApi, 'get').mockResolvedValue(preview)
  vi.spyOn(dailyApi, 'start').mockResolvedValue({
    ...preview,
    deadline: new Date(Date.now() + 60000).toISOString(),
  })
  render(
    <MemoryRouter>
      <DailyChallengePage />
    </MemoryRouter>,
  )
  expect(await screen.findByText('Months')).toBeVisible()
  await userEvent
    .setup()
    .click(screen.getByRole('button', { name: 'Start challenge' }))
  expect(await screen.findByLabelText('Your answer')).toBeVisible()
  expect(screen.getByText(/0 of 5 accepted/)).toBeVisible()
})
