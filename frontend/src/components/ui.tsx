import { useId, type ComponentProps, type ReactNode } from 'react'

export function LoadingStatus({ children }: { children: ReactNode }) {
  return (
    <p role="status">
      <span className="wg-spinner" aria-hidden="true" /> {children}
    </p>
  )
}

export type ButtonVariant =
  'primary' | 'secondary' | 'danger' | 'pink' | 'mint' | 'white'

export function Button({
  variant = 'primary',
  busy = false,
  disabled,
  children,
  className = '',
  type = 'button',
  ...props
}: ComponentProps<'button'> & {
  // primary = yellow; pink, mint and white are the other DESIGN.md fills; secondary = panel (Cancel, Leave).
  variant?: ButtonVariant
  busy?: boolean
}) {
  return (
    <button
      {...props}
      type={type}
      className={`wg-button ${className}`}
      data-variant={variant}
      disabled={disabled || busy}
      aria-busy={busy || undefined}
    >
      {busy && <span className="wg-spinner" aria-hidden="true" />}
      {children}
    </button>
  )
}

// Icon-only square button. `label` is required so the control always has an accessible name.
export function IconButton({
  label,
  variant = 'secondary',
  className = '',
  children,
  ...props
}: Omit<ComponentProps<'button'>, 'aria-label'> & {
  label: string
  variant?: ButtonVariant
}) {
  return (
    <Button
      {...props}
      variant={variant}
      aria-label={label}
      title={label}
      className={`wg-icon-button ${className}`}
    >
      {children}
    </Button>
  )
}

export function Card({ className = '', ...props }: ComponentProps<'section'>) {
  return <section {...props} className={`wg-card ${className}`} />
}

export function Badge({
  tone = 'primary',
  className = '',
  ...props
}: ComponentProps<'span'> & {
  tone?: 'primary' | 'success' | 'warning' | 'error'
}) {
  return (
    <span {...props} className={`wg-badge ${className}`} data-tone={tone} />
  )
}

export function TextField({
  label,
  id,
  error,
  ...props
}: ComponentProps<'input'> & { label: string; error?: string | undefined }) {
  const generatedId = useId()
  const fieldId = id ?? generatedId
  const errorId = `${fieldId}-error`
  return (
    <>
      <label htmlFor={fieldId}>{label}</label>
      <input
        {...props}
        id={fieldId}
        aria-invalid={error ? true : props['aria-invalid']}
        aria-describedby={
          error
            ? [props['aria-describedby'], errorId].filter(Boolean).join(' ')
            : props['aria-describedby']
        }
      />
      {error && (
        <p id={errorId} className="wg-field-error">
          {error}
        </p>
      )}
    </>
  )
}
