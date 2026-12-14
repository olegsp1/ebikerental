import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { authApi } from '../api/auth'
import { useAuth } from '../features/auth/authContext'
import type { AuthSession, PhoneCallStartResponse } from '../types/auth'

type PhoneStep = 'phone' | 'call' | 'register'

const CALL_POLL_INTERVAL_MS = 2500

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
  const [verification, setVerification] = useState<PhoneCallStartResponse | null>(null)
  const [registrationToken, setRegistrationToken] = useState<string | null>(null)
  const [profile, setProfile] = useState(initialProfile)

  const requested = safeReturnTo(searchParams.get('returnTo'), '/account')
  const target = requested.startsWith('/account') ? requested : '/account'

  const completeLogin = useCallback(
    (session: AuthSession) => {
      signIn(session)
      navigate(target, { replace: true })
    },
    [signIn, navigate, target],
  )

  const startCall = useMutation({
    mutationFn: () => authApi.startPhoneCall(phone),
    onSuccess: (data) => {
      setVerification(data)
      setPhoneStep('call')
    },
  })

  const callStatus = useQuery({
    queryKey: ['phone-call', verification?.verificationId],
    queryFn: () => authApi.getPhoneCallStatus(verification!.verificationId),
    enabled: phoneStep === 'call' && verification !== null,
    refetchInterval: (query) =>
      query.state.status !== 'error' &&
      (query.state.data?.status === 'pending' || !query.state.data)
        ? CALL_POLL_INTERVAL_MS
        : false,
    retry: false,
  })

  const callResult = callStatus.data

  useEffect(() => {
    if (!callResult) {
      return
    }

    if (callResult.status === 'authenticated' && callResult.session) {
      completeLogin(callResult.session)
      return
    }

    if (callResult.status === 'registration_required' && callResult.registrationToken) {
      // Terminal result of the external poll: the phone is confirmed, so the wizard
      // moves to the profile form. This is not derived render state.
      // oxlint-disable-next-line react/set-state-in-effect -- poll result, not render state
      setRegistrationToken(callResult.registrationToken)
      setPhoneStep('register')
    }
  }, [callResult, completeLogin])

  const registerPhone = useMutation({
    mutationFn: () => {
      if (!registrationToken) {
        throw new Error('Подтверждение телефона истекло. Начните вход заново.')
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

  function restart() {
    setVerification(null)
    setRegistrationToken(null)
    setPhoneStep('phone')
  }

  let currentError: unknown = null
  if (phoneStep === 'phone') {
    currentError = startCall.error
  } else if (phoneStep === 'call') {
    currentError = startCall.error ?? callStatus.error
  } else {
    currentError = registerPhone.error
  }

  function handleStartCall(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    startCall.mutate()
  }

  function handleRegisterPhone(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    registerPhone.mutate()
  }

  const callExpired = callResult?.status === 'expired'

  return (
    <section className="auth-card panel">
      <p className="eyebrow">Вход</p>
      <h1>Вход клиента</h1>

      {phoneStep === 'phone' && (
        <form className="form" onSubmit={handleStartCall}>
          <p className="muted">
            Введите номер телефона. Мы покажем номер, на который нужно позвонить с этого
            телефона, чтобы подтвердить, что он ваш. Код из SMS не понадобится.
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
          <button className="button" type="submit" disabled={startCall.isPending}>
            {startCall.isPending ? 'Подготовка…' : 'Подтвердить звонком'}
          </button>
        </form>
      )}

      {phoneStep === 'call' && verification !== null && (
        <div className="form">
          {callExpired ? (
            <p className="muted">
              Время ожидания звонка истекло. Запросите новый номер и позвоните ещё раз.
            </p>
          ) : (
            <>
              <p className="muted">
                Позвоните с номера <strong>{phone}</strong> на номер ниже. Отвечать не
                нужно — звонок бесплатный, вход продолжится автоматически, как только мы
                увидим вызов.
              </p>
              <p className="call-target">
                <a href={`tel:${verification.callPhone}`}>
                  {verification.callPhonePretty}
                </a>
              </p>
              {verification.callPhone2 && (
                <p className="muted">
                  Если первый номер недоступен:{' '}
                  <a href={`tel:${verification.callPhone2}`}>
                    {verification.callPhone2Pretty ?? verification.callPhone2}
                  </a>
                </p>
              )}
              <p className="muted">Ожидаем звонок…</p>
            </>
          )}
          <div className="actions">
            <button
              className="button"
              type="button"
              onClick={() => startCall.mutate()}
              disabled={startCall.isPending}
            >
              {startCall.isPending ? 'Подготовка…' : 'Получить новый номер'}
            </button>
            <button className="button button--ghost" type="button" onClick={restart}>
              Изменить номер
            </button>
          </div>
        </div>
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
