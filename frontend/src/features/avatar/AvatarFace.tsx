import { defaultAvatar, type Avatar } from './avatar.ts'
import './avatar.css'

export function AvatarFace({
  avatar = defaultAvatar,
  size = 'small',
}: {
  avatar?: Avatar
  size?: 'small' | 'large'
}) {
  return (
    <svg
      className={`avatar-face avatar-face--${size}`}
      viewBox="0 0 100 100"
      role="img"
      aria-label="Custom player character"
    >
      <circle
        className={`avatar-skin avatar-skin--${avatar.color}`}
        cx="50"
        cy="50"
        r="47"
      />
      {avatar.hair === 'short' && (
        <path
          className="avatar-hair"
          d="M20 43 Q18 12 50 13 Q82 12 80 43 Q70 30 55 31 Q42 28 20 43Z"
        />
      )}
      {avatar.hair === 'wave' && (
        <path
          className="avatar-hair"
          d="M18 45 Q8 25 25 23 Q24 9 43 15 Q58 4 67 18 Q89 17 82 43 Q70 30 55 34 Q39 28 18 45Z"
        />
      )}
      {avatar.hair === 'spiky' && (
        <path
          className="avatar-hair"
          d="M18 44 L15 16 L33 25 L41 8 L53 22 L71 7 L72 26 L88 17 L81 45 Q54 27 18 44Z"
        />
      )}
      {avatar.hair === 'bun' && (
        <>
          <circle className="avatar-hair" cx="73" cy="20" r="13" />
          <path
            className="avatar-hair"
            d="M20 43 Q18 13 51 15 Q83 15 80 43 Q61 28 46 32 Q31 30 20 43Z"
          />
        </>
      )}
      {avatar.eyes === 'round' && (
        <>
          <circle className="avatar-feature" cx="36" cy="50" r="4" />
          <circle className="avatar-feature" cx="64" cy="50" r="4" />
        </>
      )}
      {avatar.eyes === 'happy' && (
        <>
          <path
            className="avatar-line"
            d="M29 52 Q36 43 43 52 M57 52 Q64 43 71 52"
          />
        </>
      )}
      {avatar.eyes === 'sleepy' && (
        <path
          className="avatar-line"
          d="M29 51 Q36 56 43 51 M57 51 Q64 56 71 51"
        />
      )}
      {avatar.eyes === 'wink' && (
        <>
          <circle className="avatar-feature" cx="36" cy="50" r="4" />
          <path className="avatar-line" d="M57 51 Q64 56 71 51" />
        </>
      )}
      {avatar.mouth === 'smile' && (
        <path className="avatar-line" d="M38 68 Q50 81 62 68" />
      )}
      {avatar.mouth === 'grin' && (
        <path className="avatar-line" d="M32 68 Q50 85 68 68 Z" />
      )}
      {avatar.mouth === 'open' && (
        <ellipse className="avatar-feature" cx="50" cy="72" rx="8" ry="10" />
      )}
      {avatar.mouth === 'calm' && (
        <path className="avatar-line" d="M40 72 L60 72" />
      )}
    </svg>
  )
}
