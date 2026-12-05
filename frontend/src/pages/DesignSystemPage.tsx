import { useState } from 'react'
import {
  Badge,
  Button,
  Card,
  IconButton,
  TextField,
} from '../components/ui.tsx'
import {
  Chip,
  ChipGroup,
  EmptyState,
  ErrorState,
  HeroNumber,
  LetterTile,
  LoadingState,
  Panel,
  PixelIcon,
  PlayerCard,
  ProgressSlots,
  StatusBanner,
  TimerBar,
  Toggle,
  type PixelIconName,
} from '../components/pixel.tsx'

const iconNames: PixelIconName[] = [
  'arrow',
  'back',
  'menu',
  'home',
  'profile',
  'settings',
  'rules',
  'copy',
]

// Development-only showcase of every design-system component (route /dev/design-system).
export function DesignSystemPage() {
  const [modes, setModes] = useState<string[]>(['party'])
  const [sound, setSound] = useState(true)
  const toggle = (mode: string) =>
    setModes((current) =>
      current.includes(mode)
        ? current.filter((value) => value !== mode)
        : [...current, mode],
    )
  return (
    <main className="page design-system-page">
      <p className="eyebrow">Design system</p>
      <h1>Pixel components</h1>
      <Card aria-labelledby="ds-buttons">
        <h2 id="ds-buttons">Buttons</h2>
        <div className="ds-row">
          <Button>Primary</Button>
          <Button variant="pink">Call the bluff</Button>
          <Button variant="mint">Accept</Button>
          <Button variant="white">White</Button>
          <Button variant="secondary">Cancel</Button>
          <Button disabled>Disabled</Button>
          <Button busy>Saving</Button>
          {iconNames.map((name) => (
            <IconButton key={name} label={`${name} icon`}>
              <PixelIcon name={name} />
            </IconButton>
          ))}
        </div>
      </Card>
      <Card aria-labelledby="ds-tiles">
        <h2 id="ds-tiles">Tiles, chips and progress</h2>
        <div className="ds-row">
          <LetterTile letter="W" />
          <LetterTile letter="O" state="highlight" />
          <LetterTile state="empty" />
          <HeroNumber>42</HeroNumber>
        </div>
        <ChipGroup legend="Modes">
          {['party', 'online', 'daily'].map((mode) => (
            <Chip
              key={mode}
              selected={modes.includes(mode)}
              onToggle={() => toggle(mode)}
            >
              {mode}
            </Chip>
          ))}
        </ChipGroup>
        <TimerBar label="Time left" filled={9} total={12} />
        <TimerBar label="Time almost up" filled={3} total={12} low />
        <ProgressSlots label="Words found" done={2} total={5} />
        <Toggle label="Sound" checked={sound} onChange={setSound} />
      </Card>
      <Card aria-labelledby="ds-players">
        <h2 id="ds-players">Players and status</h2>
        <PlayerCard name="Anna" status="host" seat={0} current />
        <PlayerCard name="Viktor" status="ready" seat={1} />
        <PlayerCard name="Pixelpelle" status="waiting" seat={2} />
        <StatusBanner>
          Viktor lost connection – waiting to reconnect
        </StatusBanner>
        <StatusBanner tone="warning">Time is almost up</StatusBanner>
        <div className="ds-row">
          <Badge>Unranked</Badge>
          <Badge tone="success">Ready</Badge>
          <Badge tone="warning">Waiting</Badge>
          <Badge tone="error">Invalid</Badge>
        </div>
      </Card>
      <Card aria-labelledby="ds-forms">
        <h2 id="ds-forms">Forms and states</h2>
        <TextField label="Display name" defaultValue="Anna" />
        <TextField label="Lobby code" error="Enter the 6-letter code." />
        <Panel>
          <LoadingState>Searching</LoadingState>
        </Panel>
        <EmptyState title="No matches yet">
          <p>Your next game will appear here.</p>
        </EmptyState>
        <ErrorState title="Something went wrong" onRetry={() => undefined} />
      </Card>
    </main>
  )
}
