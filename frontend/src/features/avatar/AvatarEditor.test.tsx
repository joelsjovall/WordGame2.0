// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { expect, test, vi } from 'vitest'
import { AvatarEditor } from './AvatarEditor.tsx'
import { avatarApi, type Avatar } from './avatar.ts'

test('loads a saved character and submits the selected look', async () => {
  const saved: Avatar = {
    color: 'mint',
    eyes: 'round',
    hair: 'short',
    mouth: 'smile',
  }
  vi.spyOn(avatarApi, 'get').mockResolvedValue(saved)
  const save = vi
    .spyOn(avatarApi, 'save')
    .mockImplementation(async (avatar) => avatar)
  render(<AvatarEditor playerId="player-1" />)
  const user = userEvent.setup()
  await user.click(await screen.findByRole('button', { name: 'Color: peach' }))
  await user.click(screen.getByRole('button', { name: 'Eyes: wink' }))
  await user.click(screen.getByRole('button', { name: 'Save character' }))
  expect(save).toHaveBeenCalledWith({ ...saved, color: 'peach', eyes: 'wink' })
  expect(await screen.findByRole('status')).toHaveTextContent('Character saved')
})
