import {
  avatarColor,
  avatarRows,
  defaultAvatar,
  type Avatar,
} from './avatar.ts'
import './avatar.css'

// One SVG per avatar, with horizontal runs merged into single rects, so many avatars stay cheap and crisp at any size.
export function PixelAvatar({
  avatar = defaultAvatar,
  name,
  size = 40,
}: {
  avatar?: Avatar | undefined
  /** Display name for the accessible name; omit when the name is already next to the avatar. */
  name?: string | undefined
  size?: number
}) {
  const runs: { x: number; y: number; width: number; fill: string }[] = []
  avatarRows(avatar).forEach((row, y) => {
    let x = 0
    while (x < row.length) {
      const cell = row[x] ?? '.'
      let end = x + 1
      while (row[end] === cell) end += 1
      const fill = avatarColor(avatar, cell)
      if (fill) runs.push({ x, y, width: end - x, fill })
      x = end
    }
  })
  return (
    <svg
      className="pixel-avatar"
      width={size}
      height={size}
      viewBox="0 0 12 12"
      shapeRendering="crispEdges"
      {...(name
        ? { role: 'img', 'aria-label': `Avatar of ${name}` }
        : { 'aria-hidden': true })}
    >
      {runs.map((run) => (
        <rect
          key={`${run.x}-${run.y}`}
          x={run.x}
          y={run.y}
          width={run.width}
          height={1}
          fill={run.fill}
        />
      ))}
    </svg>
  )
}
