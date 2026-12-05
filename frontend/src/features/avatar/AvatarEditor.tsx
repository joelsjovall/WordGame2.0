import { useEffect, useId, useState, type KeyboardEvent } from 'react'
import { Button } from '../../components/ui.tsx'
import { apiErrorMessage } from '../../services/api/client.ts'
import { PixelAvatar } from './PixelAvatar.tsx'
import {
  avatarApi,
  avatarOptions,
  avatarPresets,
  defaultAvatar,
  randomAvatar,
  type Avatar,
} from './avatar.ts'

type Tab = {
  key: keyof Avatar
  label: string
  kind: 'color' | 'option'
  colorNames?: readonly string[]
}

const tabs: Tab[] = [
  {
    key: 'skin',
    label: 'Skin',
    kind: 'color',
    colorNames: [
      'Light',
      'Peach',
      'Tan',
      'Brown',
      'Dark brown',
      'Deep brown',
      'Green',
      'Blue',
    ],
  },
  {
    key: 'hair',
    label: 'Hair',
    kind: 'color',
    colorNames: [
      'Black',
      'Brown',
      'Blonde',
      'Red',
      'Pink',
      'Mint',
      'Purple',
      'White',
    ],
  },
  { key: 'hairStyle', label: 'Style', kind: 'option' },
  { key: 'hat', label: 'Hat', kind: 'option' },
  {
    key: 'shirt',
    label: 'Shirt',
    kind: 'color',
    colorNames: [
      'Pink',
      'Yellow',
      'Mint',
      'Purple',
      'Orange',
      'Blue',
      'White',
      'Black',
    ],
  },
]

const same = (a: Avatar, b: Avatar) =>
  (Object.keys(a) as (keyof Avatar)[]).every((key) => a[key] === b[key])

export function AvatarEditor({
  playerId,
  name,
  compact = false,
  presets = false,
  onSaved,
}: {
  playerId: string
  name?: string | undefined
  compact?: boolean
  /** Show quick-pick presets (account creation). */
  presets?: boolean
  onSaved?: (avatar: Avatar) => void
}) {
  const id = useId()
  const [saved, setSaved] = useState<Avatar>(defaultAvatar)
  const [draft, setDraft] = useState<Avatar>(defaultAvatar)
  const [tab, setTab] = useState(0)
  const [status, setStatus] = useState<'idle' | 'saving' | 'saved' | 'error'>(
    'idle',
  )
  const [error, setError] = useState('')

  useEffect(() => {
    let active = true
    void avatarApi
      .get(playerId)
      .then((value) => {
        if (!active) return
        setSaved(value)
        setDraft(value)
      })
      .catch(() => {})
    return () => {
      active = false
    }
  }, [playerId])

  function change(next: Avatar) {
    setDraft(next)
    setStatus('idle')
  }

  async function save() {
    setStatus('saving')
    setError('')
    try {
      const value = await avatarApi.save(draft)
      setSaved(value)
      setDraft(value)
      setStatus('saved')
      onSaved?.(value)
      window.dispatchEvent(new CustomEvent('wordgame:avatar-updated'))
    } catch (failure) {
      setError(apiErrorMessage(failure, 'Could not save your avatar.'))
      setStatus('error')
    }
  }

  function onTabKey(event: KeyboardEvent) {
    const step =
      event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0
    if (!step) return
    event.preventDefault()
    const next = (tab + step + tabs.length) % tabs.length
    setTab(next)
    document.getElementById(`${id}-tab-${next}`)?.focus()
  }

  const current = tabs[tab] ?? tabs[0]!
  const values = avatarOptions[current.key] as readonly string[]
  const dirty = !same(draft, saved)
  const saving = status === 'saving'

  return (
    <div className={`avatar-editor ${compact ? 'avatar-editor--compact' : ''}`}>
      <div className="avatar-preview">
        <PixelAvatar
          avatar={draft}
          name={name ?? 'you'}
          size={compact ? 96 : 144}
        />
      </div>
      <div className="avatar-options">
        {presets && (
          <ul className="avatar-presets" aria-label="Quick picks">
            {avatarPresets.map((preset) => (
              <li key={preset.label}>
                <button
                  type="button"
                  className="avatar-choice"
                  aria-pressed={same(draft, preset.avatar)}
                  onClick={() => change(preset.avatar)}
                >
                  <PixelAvatar avatar={preset.avatar} size={32} />
                  {preset.label}
                </button>
              </li>
            ))}
          </ul>
        )}
        <div
          className="avatar-tabs"
          role="tablist"
          aria-label="Avatar parts"
          onKeyDown={onTabKey}
        >
          {tabs.map((item, index) => (
            <button
              key={item.key}
              id={`${id}-tab-${index}`}
              type="button"
              role="tab"
              aria-selected={index === tab}
              aria-controls={`${id}-panel`}
              tabIndex={index === tab ? 0 : -1}
              onClick={() => setTab(index)}
            >
              {item.label}
            </button>
          ))}
        </div>
        <div
          id={`${id}-panel`}
          role="tabpanel"
          aria-labelledby={`${id}-tab-${tab}`}
          className="avatar-choices"
        >
          {values.map((value, index) => {
            const label =
              current.kind === 'color'
                ? (current.colorNames?.[index] ?? value)
                : value
            return (
              <button
                key={value}
                type="button"
                className={`avatar-choice avatar-choice--${current.kind}`}
                aria-label={`${current.label}: ${label}`}
                aria-pressed={draft[current.key] === value}
                onClick={() => change({ ...draft, [current.key]: value })}
              >
                {current.kind === 'color' ? (
                  <svg
                    className="avatar-swatch"
                    viewBox="0 0 1 1"
                    aria-hidden="true"
                  >
                    <rect width="1" height="1" fill={value} />
                  </svg>
                ) : (
                  value
                )}
              </button>
            )
          })}
        </div>
        <div className="avatar-actions">
          <Button
            variant="secondary"
            disabled={saving}
            onClick={() => change(randomAvatar())}
          >
            Randomize
          </Button>
          <Button
            variant="white"
            disabled={saving || !dirty}
            onClick={() => {
              setDraft(saved)
              setStatus('idle')
            }}
          >
            Cancel
          </Button>
          <Button
            variant="primary"
            disabled={saving || !dirty}
            onClick={() => void save()}
          >
            {saving ? 'Saving…' : 'Save avatar'}
          </Button>
        </div>
        <p role="status" className="avatar-status">
          {status === 'saved' ? 'Avatar saved' : ''}
        </p>
        {status === 'error' && <p role="alert">{error}</p>}
      </div>
    </div>
  )
}
