// Only same-origin paths are accepted as a post-login destination (no open redirects).
export function safeReturnUrl(value: string | null, fallback = '/profile') {
  if (!value || !value.startsWith('/') || value.startsWith('//'))
    return fallback
  if ([...value].some((character) => character === '\\' || character <= ' '))
    return fallback
  try {
    const url = new URL(value, 'https://wordgame.invalid')
    if (url.origin !== 'https://wordgame.invalid') return fallback
    return url.pathname + url.search + url.hash
  } catch {
    return fallback
  }
}
