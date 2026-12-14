import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { authApi } from '../api/auth'
import { useAuth } from '../features/auth/authContext'
import type { AuthSession } from '../types/auth'

function safeReturnTo(value: string | null, fallback: string): string {
  if (!value || !value.startsWith('/') || value.startsWith('//')) {
    return fallback
  }

  return value
}

export function AdminLoginPage() {
  const { signIn } = useAuth()
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()

  const [form, setForm] = useState({ login: '', password: '' })

  const login = useMutation({
    mutationFn: () => authApi.adminLogin(form.login, form.password),
    onSuccess: (session: AuthSession) => {
      signIn(session)

      const requested = safeReturnTo(searchParams.get('returnTo'), '/admin')
      const target = requested.startsWith('/admin') ? requested : '/admin'

      navigate(target, { replace: true })
    },
  })

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    login.mutate()
  }

  return (
    <section className="auth-card panel">
      <p className="eyebrow">Служебный вход</p>
      <h1>Вход администратора</h1>

      <form className="form" onSubmit={handleSubmit}>
        <label>
          Логин
          <input
            value={form.login}
            onChange={(event) =>
              setForm((current) => ({ ...current, login: event.target.value }))
            }
            autoComplete="username"
            required
          />
        </label>
        <label>
          Пароль
          <input
            type="password"
            value={form.password}
            onChange={(event) =>
              setForm((current) => ({ ...current, password: event.target.value }))
            }
            autoComplete="current-password"
            required
          />
        </label>
        <button className="button" type="submit" disabled={login.isPending}>
          {login.isPending ? 'Проверка…' : 'Войти'}
        </button>
      </form>

      {login.error !== null && (
        <p className="error">
          {login.error instanceof Error ? login.error.message : 'Неизвестная ошибка'}
        </p>
      )}
    </section>
  )
}
