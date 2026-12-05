import {
  useId,
  type ComponentProps,
  type CSSProperties,
  type ReactNode,
} from 'react'
import { Button } from './ui.tsx'

// Pixel design-system primitives (design/wordgame-pixel-design/DESIGN.md §2, docs/design-system.md). Presentation only: no game logic.

export function Panel({ className = '', ...props }: ComponentProps<'div'>) {
  return <div {...props} className={`wg-panel ${className}`} />
}

export function HeroNumber({ children }: { children: ReactNode }) {
  return <span className="wg-hero-number">{children}</span>
}

// A Scrabble-like tile. Empty tiles show "?" and are announced as an unknown letter.
export function LetterTile({
  letter,
  state = 'default',
}: {
  letter?: string
  state?: 'default' | 'highlight' | 'empty'
}) {
  const empty = state === 'empty' || !letter
  return (
    <span
      className="wg-tile"
      data-state={empty ? 'empty' : state}
      role="img"
      aria-label={empty ? 'Unknown letter' : `Letter ${letter}`}
    >
      {empty ? '?' : letter}
    </span>
  )
}

// A toggle chip; group several in ChipGroup for single- or multi-select choices.
export function Chip({
  selected,
  onToggle,
  children,
  ...props
}: Omit<ComponentProps<'button'>, 'onClick'> & {
  selected: boolean
  onToggle: () => void
}) {
  return (
    <button
      {...props}
      type="button"
      className="wg-chip"
      aria-pressed={selected}
      onClick={onToggle}
    >
      {children}
    </button>
  )
}

export function ChipGroup({
  legend,
  children,
}: {
  legend: string
  children: ReactNode
}) {
  return (
    <fieldset className="wg-chip-group">
      <legend className="sr-only">{legend}</legend>
      {children}
    </fieldset>
  )
}

// Segmented timer: `filled` of `total` blocks; the filled blocks turn pink when time is low.
export function TimerBar({
  filled,
  total = 12,
  low = false,
  label,
}: {
  filled: number
  total?: number
  low?: boolean
  label: string
}) {
  const value = Math.max(0, Math.min(total, Math.round(filled)))
  return (
    <div
      className="wg-segments"
      data-low={low}
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={total}
      aria-valuenow={value}
    >
      {Array.from({ length: total }, (_, index) => (
        <span key={index} data-filled={index < value} />
      ))}
    </div>
  )
}

// One slot per required item; completed slots fill mint.
export function ProgressSlots({
  done,
  total,
  label,
}: {
  done: number
  total: number
  label: string
}) {
  const value = Math.max(0, Math.min(total, done))
  return (
    <div
      className="wg-segments wg-slots"
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={total}
      aria-valuenow={value}
      aria-valuetext={`${value} of ${total}`}
    >
      {Array.from({ length: total }, (_, index) => (
        <span key={index} data-filled={index < value} />
      ))}
    </div>
  )
}

const frameColors = ['--px-mint', '--px-pink', '--px-purple', '--px-yellow']

// The avatar slot is a child (F062 supplies pixel avatars); the frame color rotates per seat.
export function PlayerCard({
  name,
  status,
  statusText,
  seat = 0,
  current = false,
  avatar,
}: {
  name: string
  status?: 'host' | 'ready' | 'waiting'
  statusText?: string
  seat?: number
  current?: boolean
  avatar?: ReactNode
}) {
  const text =
    statusText ??
    (status === 'host'
      ? 'Host'
      : status === 'ready'
        ? 'Ready'
        : status === 'waiting'
          ? 'Waiting…'
          : undefined)
  return (
    <div className="wg-panel wg-player-card" data-current={current}>
      <span
        className="wg-player-frame"
        style={
          {
            '--frame': `var(${frameColors[seat % frameColors.length]})`,
          } as CSSProperties
        }
        aria-hidden="true"
      >
        {avatar ?? name.trim().charAt(0).toUpperCase()}
      </span>
      <div>
        <p className="wg-player-name">
          {name}
          {current && <span className="sr-only"> (you)</span>}
        </p>
        {text && (
          <p className="wg-player-status" data-status={status}>
            {text}
          </p>
        )}
      </div>
    </div>
  )
}

export function StatusBanner({
  tone = 'info',
  children,
}: {
  tone?: 'info' | 'warning'
  children: ReactNode
}) {
  return (
    <div
      className="wg-banner"
      data-tone={tone}
      role={tone === 'warning' ? 'alert' : 'status'}
    >
      {children}
    </div>
  )
}

// A native checkbox exposed as a switch, so keyboard and form behaviour come from the platform.
export function Toggle({
  label,
  checked,
  onChange,
  disabled,
}: {
  label: string
  checked: boolean
  onChange: (checked: boolean) => void
  disabled?: boolean
}) {
  const id = useId()
  return (
    <label className="wg-toggle" htmlFor={id}>
      <input
        id={id}
        type="checkbox"
        role="switch"
        checked={checked}
        disabled={disabled}
        onChange={(event) => onChange(event.target.checked)}
      />
      <span>{label}</span>
    </label>
  )
}

export function LoadingState({ children }: { children: ReactNode }) {
  return (
    <div className="wg-state" role="status">
      <p className="wg-state-title">
        {children}
        <span className="wg-dots" aria-hidden="true">
          <span>.</span>
          <span>.</span>
          <span>.</span>
        </span>
      </p>
    </div>
  )
}

export function EmptyState({
  title,
  children,
}: {
  title: string
  children?: ReactNode
}) {
  return (
    <div className="wg-state">
      <p className="wg-state-title">{title}</p>
      {children}
    </div>
  )
}

export function ErrorState({
  title,
  onRetry,
  children,
}: {
  title: string
  onRetry?: () => void
  children?: ReactNode
}) {
  return (
    <div className="wg-state" data-tone="error" role="alert">
      <p className="wg-state-title">{title}</p>
      {children}
      {onRetry && (
        <Button variant="secondary" onClick={onRetry}>
          Retry
        </Button>
      )}
    </div>
  )
}

// Blocky 10×10 icons drawn from character maps ('#' = filled cell); crisp edges, never emoji.
const iconMaps = {
  arrow: [
    '..........',
    '.....#....',
    '.....##...',
    '.....###..',
    '#########.',
    '#########.',
    '.....###..',
    '.....##...',
    '.....#....',
    '..........',
  ],
  menu: [
    '..........',
    '##########',
    '##########',
    '..........',
    '##########',
    '##########',
    '..........',
    '##########',
    '##########',
    '..........',
  ],
  home: [
    '....##....',
    '...####...',
    '..######..',
    '.########.',
    '##########',
    '.########.',
    '.##....##.',
    '.##.##.##.',
    '.##.##.##.',
    '.########.',
  ],
  profile: [
    '...####...',
    '..######..',
    '..######..',
    '..######..',
    '...####...',
    '..........',
    '.########.',
    '##########',
    '##########',
    '##########',
  ],
  settings: [
    '....##....',
    '.#.####.#.',
    '..######..',
    '.###..###.',
    '####..####',
    '####..####',
    '.###..###.',
    '..######..',
    '.#.####.#.',
    '....##....',
  ],
  rules: [
    '..######..',
    '.##....##.',
    '.......##.',
    '......##..',
    '....###...',
    '....##....',
    '....##....',
    '..........',
    '....##....',
    '....##....',
  ],
  copy: [
    '######....',
    '#....#....',
    '#.######..',
    '#.#....#..',
    '#.#....#..',
    '###....#..',
    '..#....#..',
    '..#....#..',
    '..######..',
    '..........',
  ],
} as const

export type PixelIconName = keyof typeof iconMaps | 'back'

function iconPath(rows: readonly string[]) {
  return rows
    .flatMap((row, y) =>
      [...row].map((cell, x) => (cell === '#' ? `M${x} ${y}h1v1h-1z` : '')),
    )
    .join('')
}

const iconPaths: Record<PixelIconName, string> = {
  ...(Object.fromEntries(
    Object.entries(iconMaps).map(([name, rows]) => [name, iconPath(rows)]),
  ) as Record<keyof typeof iconMaps, string>),
  back: iconPath(iconMaps.arrow.map((row) => [...row].reverse().join(''))),
}

// Decorative by default; pass `label` only when the icon itself carries meaning.
export function PixelIcon({
  name,
  label,
}: {
  name: PixelIconName
  label?: string
}) {
  return (
    <svg
      className="wg-pixel-icon"
      viewBox="0 0 10 10"
      shapeRendering="crispEdges"
      role={label ? 'img' : undefined}
      aria-label={label}
      aria-hidden={label ? undefined : true}
      focusable="false"
    >
      <path d={iconPaths[name]} />
    </svg>
  )
}
