import { createContext, useContext } from 'react'
import type { AuthSession } from '../../types/auth'

export interface AuthContextValue {
  session: AuthSession | null
  isAuthenticated: boolean
  isAdmin: boolean
  isSuperAdmin: boolean
  signIn: (session: AuthSession) => void
  signOut: () => void
}

export const AuthContext = createContext<AuthContextValue | null>(null)

export function useAuth(): AuthContextValue {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used inside AuthProvider')
  }

  return context
}
