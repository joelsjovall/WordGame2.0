import { useEffect, useState } from 'react'
import { apiErrorMessage } from '../../services/api/client.ts'
import { AvatarFace } from './AvatarFace.tsx'
import { avatarApi, defaultAvatar, type Avatar } from './avatar.ts'

const choices: { key: keyof Avatar; label: string; values: string[] }[] = [
  {
    key: 'color',
    label: 'Color',
    values: ['mint', 'peach', 'lavender', 'sky', 'sunny', 'rose'],
  },
  { key: 'eyes', label: 'Eyes', values: ['round', 'happy', 'sleepy', 'wink'] },
  {
    key: 'hair',
    label: 'Hair',
    values: ['short', 'wave', 'spiky', 'bun', 'none'],
  },
  { key: 'mouth', label: 'Mouth', values: ['smile', 'grin', 'open', 'calm'] },
]

export function AvatarEditor({
  playerId,
  compact = false,
  onSaved,
}: {
  playerId: string
  compact?: boolean
  onSaved?: (avatar: Avatar) => void
}) {
  const [avatar, setAvatar] = useState<Avatar>(defaultAvatar)
  const [busy, setBusy] = useState(false)
  const [message, setMessage] = useState('')

  useEffect(() => {
    let active = true
    void avatarApi
      .get(playerId)
      .then((value) => {
        if (active) setAvatar(value)
      })
      .catch(() => {})
    return () => {
      active = false
    }
  }, [playerId])

  async function save() {
    setBusy(true)
    setMessage('')
    try {
      const saved = await avatarApi.save(avatar)
      setAvatar(saved)
      setMessage('Character saved')
      onSaved?.(saved)
      window.dispatchEvent(new CustomEvent('wordgame:avatar-updated'))
    } catch (error) {
      setMessage(apiErrorMessage(error, 'Could not save your character.'))
    } finally {
      setBusy(false)
    }
  }

  return (
    <div className={`avatar-editor ${compact ? 'avatar-editor--compact' : ''}`}>
      <div className="avatar-preview">
        <AvatarFace avatar={avatar} size="large" />
      </div>
      <div className="avatar-options">
        {choices.map(({ key, label, values }) => (
          <fieldset key={key}>
            <legend>{label}</legend>
            <div className="avatar-choices">
              {values.map((value) => (
                <button
                  key={value}
                  type="button"
                  className="avatar-choice"
                  aria-label={`${label}: ${value}`}
                  aria-pressed={avatar[key] === value}
                  onClick={() => {
                    setAvatar((current) => ({ ...current, [key]: value }))
                    setMessage('')
                  }}
                >
                  {key === 'color' ? (
                    <span className={`avatar-swatch avatar-swatch--${value}`} />
                  ) : (
                    value
                  )}
                </button>
              ))}
            </div>
          </fieldset>
        ))}
        <button type="button" disabled={busy} onClick={() => void save()}>
          {busy ? 'Saving…' : 'Save character'}
        </button>
        {message && <p role="status">{message}</p>}
      </div>
    </div>
  )
}
