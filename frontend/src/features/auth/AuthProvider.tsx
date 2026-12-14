import { useCallback, useEffect, useMemo, useState } from 'react'
import type { PropsWithChildren } from 'react'
import {
  AUTH_UNAUTHORIZED_EVENT,
  clearStoredAuthSession,
  readStoredAuthSession,
  writeStoredAuthSession,
} from '../../api/authStorage'
import type { AuthSession } from '../../types/auth'
import { AuthContext } from './authContext'

export function AuthProvider({ children }: PropsWithChildren) {
  const [session, setSession] = useState<AuthSession | null>(() => readStoredAuthSession())

  useEffect(() => {
    const handleUnauthorized = () => {
      clearStoredAuthSession()
      setSession(null)
    }

    window.addEventListener(AUTH_UNAUTHORIZED_EVENT, handleUnauthorized)
    return () => window.removeEventListener(AUTH_UNAUTHORIZED_EVENT, handleUnauthorized)
  }, [])

  const signIn = useCallback((nextSession: AuthSession) => {
    writeStoredAuthSession(nextSession)
    setSession(nextSession)
  }, [])

  const signOut = useCallback(() => {
    clearStoredAuthSession()
    setSession(null)
  }, [])

  const value = useMemo(
    () => ({
      session,
      isAuthenticated: session !== null,
      isAdmin: session?.role === 'admin',
      isSuperAdmin: session?.role === 'admin' && session.adminRole === 'admin',
      signIn,
      signOut,
    }),
    [session, signIn, signOut],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}
