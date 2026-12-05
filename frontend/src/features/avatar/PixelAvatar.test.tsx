// @vitest-environment jsdom
import { render, screen } from '@testing-library/react'
import { expect, test } from 'vitest'
import { PixelAvatar } from './PixelAvatar.tsx'
import {
  avatarOptions,
  avatarRows,
  defaultAvatar,
  randomAvatar,
} from './avatar.ts'

test('renders one 12×12 SVG named after the player at the requested size', () => {
  const { container } = render(
    <PixelAvatar avatar={defaultAvatar} name="Alice" size={24} />,
  )
  const svg = screen.getByRole('img', { name: 'Avatar of Alice' })
  expect(svg).toHaveAttribute('viewBox', '0 0 12 12')
  expect(svg).toHaveAttribute('width', '24')
  expect(container.querySelectorAll('svg')).toHaveLength(1)
  const fills = Array.from(svg.querySelectorAll('rect')).map((rect) =>
    rect.getAttribute('fill'),
  )
  expect(fills).toEqual(
    expect.arrayContaining([
      defaultAvatar.skin,
      defaultAvatar.hair,
      defaultAvatar.shirt,
    ]),
  )
  // Merged runs cover exactly the painted cells.
  const painted = avatarRows(defaultAvatar).join('').replaceAll('.', '').length
  const covered = Array.from(svg.querySelectorAll('rect')).reduce(
    (sum, rect) => sum + Number(rect.getAttribute('width')),
    0,
  )
  expect(covered).toBe(painted)
})

test('without a name the avatar is decorative', () => {
  const { container } = render(<PixelAvatar />)
  expect(container.querySelector('svg')).toHaveAttribute('aria-hidden', 'true')
  expect(screen.queryByRole('img')).not.toBeInTheDocument()
})

test('styles and hats change the grid and random avatars stay in the allow-list', () => {
  const rows = avatarRows({
    ...defaultAvatar,
    hairStyle: 'mohawk',
    hat: 'crown',
  })
  expect(rows).toHaveLength(12)
  expect(rows.every((row) => row.length === 12)).toBe(true)
  expect(rows[0]).toBe('..K..KK..K..')
  expect(avatarRows({ ...defaultAvatar, hairStyle: 'long' })[5]).toBe(
    '.HSSESSESSH.',
  )
  const avatar = randomAvatar(() => 0.99)
  expect(avatar).toEqual({
    skin: avatarOptions.skin.at(-1),
    hair: avatarOptions.hair.at(-1),
    shirt: avatarOptions.shirt.at(-1),
    hairStyle: 'mohawk',
    hat: 'crown',
  })
})
