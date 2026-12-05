// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { useState } from 'react'
import { expect, test, vi } from 'vitest'
import {
  Chip,
  ChipGroup,
  ErrorState,
  LetterTile,
  PixelIcon,
  PlayerCard,
  ProgressSlots,
  StatusBanner,
  TimerBar,
  Toggle,
} from './pixel.tsx'
import { IconButton, TextField } from './ui.tsx'

test('letter tiles announce the letter or an unknown letter', () => {
  render(
    <>
      <LetterTile letter="W" state="highlight" />
      <LetterTile state="empty" />
    </>,
  )
  expect(screen.getByRole('img', { name: 'Letter W' })).toHaveTextContent('W')
  expect(screen.getByRole('img', { name: 'Unknown letter' })).toHaveTextContent(
    '?',
  )
})

test('chips expose their selected state and toggle with the keyboard', async () => {
  function Modes() {
    const [selected, setSelected] = useState(false)
    return (
      <ChipGroup legend="Modes">
        <Chip selected={selected} onToggle={() => setSelected(!selected)}>
          Party
        </Chip>
      </ChipGroup>
    )
  }
  render(<Modes />)
  expect(screen.getByRole('group', { name: 'Modes' })).toBeVisible()
  const chip = screen.getByRole('button', { name: 'Party' })
  expect(chip).toHaveAttribute('aria-pressed', 'false')
  chip.focus()
  await userEvent.setup().keyboard('{Enter}')
  expect(chip).toHaveAttribute('aria-pressed', 'true')
})

test('timer and progress slots report clamped values', () => {
  render(
    <>
      <TimerBar label="Time left" filled={20} total={12} low />
      <ProgressSlots label="Words found" done={2} total={5} />
    </>,
  )
  const timer = screen.getByRole('progressbar', { name: 'Time left' })
  expect(timer).toHaveAttribute('aria-valuenow', '12')
  expect(timer).toHaveAttribute('data-low', 'true')
  expect(
    screen.getByRole('progressbar', { name: 'Words found' }),
  ).toHaveAttribute('aria-valuetext', '2 of 5')
})

test('the toggle is a keyboard-operable switch', async () => {
  const onChange = vi.fn()
  render(<Toggle label="Sound" checked={false} onChange={onChange} />)
  const toggle = screen.getByRole('switch', { name: 'Sound' })
  toggle.focus()
  await userEvent.setup().keyboard(' ')
  expect(onChange).toHaveBeenCalledWith(true)
})

test('player cards show status in text and mark the current player', () => {
  render(<PlayerCard name="Anna" status="ready" seat={1} current />)
  expect(screen.getByText('Ready')).toBeVisible()
  expect(screen.getByText(/Anna/)).toHaveTextContent('Anna (you)')
})

test('banners, errors and icon buttons are announced', async () => {
  const retry = vi.fn()
  render(
    <>
      <StatusBanner>Viktor reconnected</StatusBanner>
      <ErrorState title="Something went wrong" onRetry={retry} />
      <IconButton label="Open menu">
        <PixelIcon name="menu" />
      </IconButton>
    </>,
  )
  expect(screen.getByRole('status')).toHaveTextContent('Viktor reconnected')
  expect(screen.getByRole('alert')).toHaveTextContent('Something went wrong')
  await userEvent.setup().click(screen.getByRole('button', { name: 'Retry' }))
  expect(retry).toHaveBeenCalledOnce()
  const menu = screen.getByRole('button', { name: 'Open menu' })
  expect(menu.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
})

test('text field errors are linked to the input', () => {
  render(<TextField label="Lobby code" error="Enter the 6-letter code." />)
  const input = screen.getByLabelText('Lobby code')
  expect(input).toHaveAttribute('aria-invalid', 'true')
  expect(input).toHaveAccessibleDescription('Enter the 6-letter code.')
})
