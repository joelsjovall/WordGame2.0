// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { AvatarEditor } from './AvatarEditor.tsx'
import { avatarApi, defaultAvatar, type Avatar } from './avatar.ts'
import { ApiError } from '../../services/api/client.ts'

const saved: Avatar = { ...defaultAvatar, hairStyle: 'long' }

test('tabs change the live preview and save sends the selected look', async () => {
  vi.spyOn(avatarApi, 'get').mockResolvedValue(saved)
  let finish: (value: Avatar) => void = () => {}
  const save = vi.spyOn(avatarApi, 'save').mockImplementation(
    () =>
      new Promise<Avatar>((resolve) => {
        finish = resolve
      }),
  )
  render(<AvatarEditor playerId="player-1" name="Alice" />)
  const user = userEvent.setup()
  expect(
    await screen.findByRole('button', { name: 'Skin: Light' }),
  ).toHaveAttribute('aria-pressed', 'false')
  expect(screen.getByRole('button', { name: 'Save avatar' })).toBeDisabled()
  await user.click(screen.getByRole('button', { name: 'Skin: Blue' }))
  await user.click(screen.getByRole('tab', { name: 'Hat' }))
  expect(screen.getByRole('tab', { name: 'Hat' })).toHaveAttribute(
    'aria-selected',
    'true',
  )
  await user.click(screen.getByRole('button', { name: 'Hat: crown' }))
  expect(screen.getByRole('img', { name: 'Avatar of Alice' })).toBeVisible()
  await user.click(screen.getByRole('button', { name: 'Save avatar' }))
  const next = { ...saved, skin: '#7FB2FF', hat: 'crown' }
  expect(save).toHaveBeenCalledWith(next)
  expect(screen.getByRole('button', { name: 'Saving…' })).toBeDisabled()
  finish(next)
  expect(await screen.findByRole('status')).toHaveTextContent('Avatar saved')
})

test('cancel discards unsaved changes and errors keep the draft', async () => {
  vi.spyOn(avatarApi, 'get').mockResolvedValue(saved)
  vi.spyOn(avatarApi, 'save').mockRejectedValue(
    new ApiError(429, { title: 'Too many requests. Try again shortly.' }),
  )
  render(<AvatarEditor playerId="player-1" />)
  const user = userEvent.setup()
  await user.click(await screen.findByRole('tab', { name: 'Style' }))
  await user.click(screen.getByRole('button', { name: 'Style: mohawk' }))
  await user.click(screen.getByRole('button', { name: 'Save avatar' }))
  expect(await screen.findByRole('alert')).toHaveTextContent(
    'Too many requests',
  )
  expect(screen.getByRole('button', { name: 'Style: mohawk' })).toHaveAttribute(
    'aria-pressed',
    'true',
  )
  await user.click(screen.getByRole('button', { name: 'Cancel' }))
  expect(screen.getByRole('button', { name: 'Style: long' })).toHaveAttribute(
    'aria-pressed',
    'true',
  )
  expect(screen.getByRole('button', { name: 'Cancel' })).toBeDisabled()
})

test('randomize only picks allow-listed values', async () => {
  vi.spyOn(avatarApi, 'get').mockResolvedValue(saved)
  render(<AvatarEditor playerId="player-1" />)
  await userEvent
    .setup()
    .click(await screen.findByRole('button', { name: 'Randomize' }))
  expect(screen.getAllByRole('button', { pressed: true })).toHaveLength(1)
})
