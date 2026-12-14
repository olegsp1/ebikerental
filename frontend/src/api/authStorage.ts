import type { AuthSession } from '../types/auth'

const STORAGE_KEY = 'ebikerental.auth.session'

export const AUTH_UNAUTHORIZED_EVENT = 'ebikerental:unauthorized'

function isAuthSession(value: unknown): value is AuthSession {
  if (typeof value !== 'object' || value === null) {
    return false
  }

  const session = value as Partial<AuthSession>
  return (
    typeof session.accessToken === 'string' &&
    session.accessToken.length > 0 &&
    typeof session.expiresAt === 'string' &&
    (session.role === 'customer' || session.role === 'admin') &&
    typeof session.displayName === 'string'
  )
}

export function readStoredAuthSession(): AuthSession | null {
  const raw = window.localStorage.getItem(STORAGE_KEY)
  if (!raw) {
    return null
  }

  try {
    const parsed: unknown = JSON.parse(raw)
    if (!isAuthSession(parsed)) {
      clearStoredAuthSession()
      return null
    }

    if (new Date(parsed.expiresAt).getTime() <= Date.now()) {
      clearStoredAuthSession()
      return null
    }

    return parsed
  } catch {
    clearStoredAuthSession()
    return null
  }
}

export function writeStoredAuthSession(session: AuthSession) {
  window.localStorage.setItem(STORAGE_KEY, JSON.stringify(session))
}

export function clearStoredAuthSession() {
  window.localStorage.removeItem(STORAGE_KEY)
}

export function getStoredAccessToken(): string | null {
  if (window.localStorage.getItem(STORAGE_KEY) === null) {
    return null
  }

  const session = readStoredAuthSession()
  if (session) {
    return session.accessToken
  }

  // The session existed but was expired or malformed and has just been removed.
  window.dispatchEvent(new Event(AUTH_UNAUTHORIZED_EVENT))
  return null
}
