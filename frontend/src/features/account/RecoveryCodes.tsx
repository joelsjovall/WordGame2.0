import { useState } from 'react'

export function RecoveryCodes({
  codes,
  expiresAt,
}: {
  codes: string[]
  expiresAt: string | null
}) {
  const [copied, setCopied] = useState(false)
  async function copy() {
    try {
      await navigator.clipboard.writeText(codes.join('\n'))
      setCopied(true)
    } catch {
      setCopied(false)
    }
  }
  function download() {
    const url = URL.createObjectURL(
      new Blob([codes.join('\n') + '\n'], { type: 'text/plain' }),
    )
    const link = document.createElement('a')
    link.href = url
    link.download = 'wordgame-recovery-codes.txt'
    link.click()
    URL.revokeObjectURL(url)
  }
  return (
    <section
      className="account-recovery-codes"
      aria-labelledby="recovery-codes-title"
    >
      <h2 id="recovery-codes-title">Save your recovery codes</h2>
      <p>
        These codes appear only once. Store them somewhere private. Each code
        can recover your account once if you forget your password.{' '}
        {expiresAt ? (
          <>
            They expire on{' '}
            <time dateTime={expiresAt}>
              {new Date(expiresAt).toLocaleDateString()}
            </time>
            .
          </>
        ) : (
          <>They do not expire.</>
        )}{' '}
        Replace them in Account settings if they are lost or exposed.
      </p>
      <ul aria-label="Recovery codes">
        {codes.map((code) => (
          <li key={code}>{code}</li>
        ))}
      </ul>
      <div className="account-actions">
        <button type="button" onClick={() => void copy()}>
          Copy codes
        </button>
        <button type="button" onClick={download}>
          Download codes
        </button>
      </div>
      {copied && <p role="status">Codes copied. Keep them private.</p>}
    </section>
  )
}
