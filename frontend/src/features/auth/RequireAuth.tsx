import type { ReactNode } from 'react'
import { Navigate, useLocation } from 'react-router-dom'
import type { AuthRole } from '../../types/auth'
import { useAuth } from './authContext'

export function RequireAuth({
  role,
  loginPath = '/login',
  children,
}: {
  role?: AuthRole
  loginPath?: string
  children: ReactNode
}) {
  const { session } = useAuth()
  const location = useLocation()

  if (!session) {
    const returnTo = `${location.pathname}${location.search}`
    return (
      <Navigate to={`${loginPath}?returnTo=${encodeURIComponent(returnTo)}`} replace />
    )
  }

  if (role && session.role !== role) {
    return <Navigate to={session.role === 'admin' ? '/admin' : '/account'} replace />
  }

  return children
}
