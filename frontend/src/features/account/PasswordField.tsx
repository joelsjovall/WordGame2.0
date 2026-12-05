import { useId, useState } from 'react'

export const minimumPasswordLength = 15

// Show/hide, paste and password managers are allowed (authentication.md §2). The rule is shown before typing.
export function PasswordField({
  id,
  label = 'Password',
  value,
  onChange,
  autoComplete,
  disabled,
  showRule = false,
}: {
  id: string
  label?: string
  value: string
  onChange: (value: string) => void
  autoComplete: 'new-password' | 'current-password'
  disabled?: boolean
  showRule?: boolean
}) {
  const [visible, setVisible] = useState(false)
  const hint = useId()
  return (
    <>
      <label htmlFor={id}>{label}</label>
      <div className="password-field">
        <input
          id={id}
          type={visible ? 'text' : 'password'}
          autoComplete={autoComplete}
          required
          minLength={showRule ? minimumPasswordLength : undefined}
          maxLength={128}
          value={value}
          disabled={disabled}
          aria-describedby={showRule ? hint : undefined}
          onChange={(event) => onChange(event.target.value)}
        />
        <button
          type="button"
          className="password-toggle"
          aria-controls={id}
          aria-label={visible ? 'Hide password' : 'Show password'}
          onClick={() => setVisible(!visible)}
        >
          {visible ? 'Hide' : 'Show'}
        </button>
      </div>
      {showRule && (
        <p id={hint} className="account-hint">
          At least {minimumPasswordLength} characters – a passphrase works
          great, and password managers are welcome.{' '}
          <span aria-hidden="true">
            {Math.min(value.length, minimumPasswordLength)} /{' '}
            {minimumPasswordLength}
          </span>
        </p>
      )}
    </>
  )
}
