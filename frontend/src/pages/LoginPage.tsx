import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { authApi } from '../api/auth'
import { useAuth } from '../features/auth/authContext'
import type { AuthSession, PhoneCodeResponse } from '../types/auth'

type PhoneStep = 'phone' | 'code' | 'register'

const initialProfile = {
  lastName: '',
  firstName: '',
  middleName: '',
  birthDate: '',
}

const maxBirthDate = new Date().toISOString().slice(0, 10)

function safeReturnTo(value: string | null, fallback: string): string {
  if (!value || !value.startsWith('/') || value.startsWith('//')) {
    return fallback
  }

  return value
}

function errorMessage(error: unknown): string {
  return error instanceof Error ? error.message : 'Неизвестная ошибка'
}

export function LoginPage() {
  const { signIn } = useAuth()
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()

  const [phoneStep, setPhoneStep] = useState<PhoneStep>('phone')
  const [phone, setPhone] = useState('')
  const [code, setCode] = useState('')
  const [codeInfo, setCodeInfo] = useState<PhoneCodeResponse | null>(null)
  const [registrationToken, setRegistrationToken] = useState<string | null>(null)
  const [profile, setProfile] = useState(initialProfile)

  function completeLogin(session: AuthSession) {
    signIn(session)

    const requested = safeReturnTo(searchParams.get('returnTo'), '/account')
    const target = requested.startsWith('/account') ? requested : '/account'

    navigate(target, { replace: true })
  }

  const requestCode = useMutation({
    mutationFn: () => authApi.requestPhoneCode(phone),
    onSuccess: (data) => {
      setCodeInfo(data)
      setCode('')
      setPhoneStep('code')
    },
  })

  const verifyCode = useMutation({
    mutationFn: () => authApi.verifyPhoneCode(phone, code),
    onSuccess: (data) => {
      if (data.status === 'authenticated' && data.session) {
        completeLogin(data.session)
        return
      }

      if (data.registrationToken) {
        setRegistrationToken(data.registrationToken)
        setPhoneStep('register')
      }
    },
  })

  const registerPhone = useMutation({
    mutationFn: () => {
      if (!registrationToken) {
        throw new Error('Подтверждение телефона истекло. Запросите новый код.')
      }

      return authApi.registerPhone({
        registrationToken,
        lastName: profile.lastName,
        firstName: profile.firstName,
        middleName: profile.middleName.trim() || null,
        birthDate: profile.birthDate,
      })
    },
    onSuccess: completeLogin,
  })

  let currentError: unknown = null
  if (phoneStep === 'phone') {
    currentError = requestCode.error
  } else if (phoneStep === 'code') {
    currentError = verifyCode.error ?? requestCode.error
  } else {
    currentError = registerPhone.error
  }

  function handleRequestCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    requestCode.mutate()
  }

  function handleVerifyCode(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    verifyCode.mutate()
  }

  function handleRegisterPhone(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    registerPhone.mutate()
  }

  return (
    <section className="auth-card panel">
      <p className="eyebrow">Вход</p>
      <h1>Вход клиента</h1>

      {phoneStep === 'phone' && (
        <form className="form" onSubmit={handleRequestCode}>
          <p className="muted">
            Введите номер телефона. Мы отправим одноразовый код для входа.
          </p>
          <label>
            Телефон
            <input
              value={phone}
              onChange={(event) => setPhone(event.target.value)}
              placeholder="+7 900 000-00-00"
              autoComplete="tel"
              inputMode="tel"
              required
            />
          </label>
          <button className="button" type="submit" disabled={requestCode.isPending}>
            {requestCode.isPending ? 'Отправка…' : 'Получить код'}
          </button>
        </form>
      )}

      {phoneStep === 'code' && (
        <form className="form" onSubmit={handleVerifyCode}>
          <p className="muted">
            Код отправлен на {phone}.{' '}
            {codeInfo?.testCode && (
              <>
                Тестовый код: <strong>{codeInfo.testCode}</strong>
              </>
            )}
          </p>
          <label>
            Код из SMS
            <input
              value={code}
              onChange={(event) => setCode(event.target.value)}
              placeholder="1234"
              autoComplete="one-time-code"
              inputMode="numeric"
              required
            />
          </label>
          <div className="actions">
            <button className="button" type="submit" disabled={verifyCode.isPending}>
              {verifyCode.isPending ? 'Проверка…' : 'Войти'}
            </button>
            <button
              className="button button--ghost"
              type="button"
              onClick={() => requestCode.mutate()}
              disabled={requestCode.isPending}
            >
              Отправить снова
            </button>
            <button
              className="button button--ghost"
              type="button"
              onClick={() => setPhoneStep('phone')}
            >
              Изменить номер
            </button>
          </div>
        </form>
      )}

      {phoneStep === 'register' && (
        <form className="form" onSubmit={handleRegisterPhone}>
          <p className="muted">
            Телефон подтверждён. Заполните данные профиля для первого входа.
          </p>
          <div className="form-grid">
            <label>
              Фамилия
              <input
                value={profile.lastName}
                onChange={(event) =>
                  setProfile((current) => ({ ...current, lastName: event.target.value }))
                }
                autoComplete="family-name"
                required
              />
            </label>
            <label>
              Имя
              <input
                value={profile.firstName}
                onChange={(event) =>
                  setProfile((current) => ({ ...current, firstName: event.target.value }))
                }
                autoComplete="given-name"
                required
              />
            </label>
            <label>
              Отчество
              <input
                value={profile.middleName}
                onChange={(event) =>
                  setProfile((current) => ({ ...current, middleName: event.target.value }))
                }
                autoComplete="additional-name"
              />
            </label>
            <label>
              Дата рождения
              <input
                type="date"
                value={profile.birthDate}
                onChange={(event) =>
                  setProfile((current) => ({ ...current, birthDate: event.target.value }))
                }
                min="1900-01-01"
                max={maxBirthDate}
                required
              />
            </label>
          </div>
          <button className="button" type="submit" disabled={registerPhone.isPending}>
            {registerPhone.isPending ? 'Создание…' : 'Создать аккаунт'}
          </button>
        </form>
      )}

      {currentError !== null && <p className="error">{errorMessage(currentError)}</p>}
    </section>
  )
}
