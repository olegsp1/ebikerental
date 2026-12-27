import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery } from '@tanstack/react-query'
import { useNavigate, useSearchParams } from 'react-router-dom'
import { authApi } from '../api/auth'
import { useAuth } from '../features/auth/authContext'
import type { AuthSession, PhoneCallStartResponse } from '../types/auth'

type PhoneStep = 'phone' | 'call' | 'register'

const CALL_POLL_INTERVAL_MS = 2500
const NAME_MAX_LENGTH = 100
const NON_LETTER_PATTERN = /[^\p{L}]/gu

function sanitizeName(value: string): string {
  return value.replace(NON_LETTER_PATTERN, '').slice(0, NAME_MAX_LENGTH)
}

const initialProfile = {
  lastName: '',
  firstName: '',
  middleName: '',
  email: '',
  privacyPolicyAccepted: false,
  personalDataConsentAccepted: false,
}

const privacyPolicyUrl = '/docs/privacy_policy_final.pdf'
const personalDataConsentUrl = `/docs/${encodeURIComponent('сonsent_Personal_Data.pdf')}`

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
  const target =
    requested.startsWith('/account') || requested.startsWith('/bikes/')
      ? requested
      : '/account'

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
        email: profile.email,
        privacyPolicyAccepted: profile.privacyPolicyAccepted,
        personalDataConsentAccepted: profile.personalDataConsentAccepted,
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
    if (!profile.privacyPolicyAccepted || !profile.personalDataConsentAccepted) {
      return
    }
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
                  setProfile((current) => ({
                    ...current,
                    lastName: sanitizeName(event.target.value),
                  }))
                }
                autoComplete="family-name"
                title="Только буквы"
                maxLength={NAME_MAX_LENGTH}
                required
              />
            </label>
            <label>
              Имя
              <input
                value={profile.firstName}
                onChange={(event) =>
                  setProfile((current) => ({
                    ...current,
                    firstName: sanitizeName(event.target.value),
                  }))
                }
                autoComplete="given-name"
                title="Только буквы"
                maxLength={NAME_MAX_LENGTH}
                required
              />
            </label>
            <label>
              Отчество
              <input
                value={profile.middleName}
                onChange={(event) =>
                  setProfile((current) => ({
                    ...current,
                    middleName: sanitizeName(event.target.value),
                  }))
                }
                autoComplete="additional-name"
                title="Только буквы"
                maxLength={NAME_MAX_LENGTH}
              />
            </label>
            <label className="field-wide">
              Электронная почта
              <input
                type="email"
                value={profile.email}
                onChange={(event) =>
                  setProfile((current) => ({ ...current, email: event.target.value }))
                }
                placeholder="name@example.com"
                autoComplete="email"
                required
              />
            </label>
          </div>
          <div className="consent-list">
            <label className="consent-field">
              <input
                type="checkbox"
                checked={profile.privacyPolicyAccepted}
                onChange={(event) =>
                  setProfile((current) => ({
                    ...current,
                    privacyPolicyAccepted: event.target.checked,
                  }))
                }
                required
              />
              <span>
                Я ознакомился с{' '}
                <a
                  href={privacyPolicyUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  политикой обработки персональных данных
                </a>
              </span>
            </label>
            <label className="consent-field">
              <input
                type="checkbox"
                checked={profile.personalDataConsentAccepted}
                onChange={(event) =>
                  setProfile((current) => ({
                    ...current,
                    personalDataConsentAccepted: event.target.checked,
                  }))
                }
                required
              />
              <span>
                Я предоставляю{' '}
                <a
                  href={personalDataConsentUrl}
                  target="_blank"
                  rel="noopener noreferrer"
                >
                  согласие на обработку персональных данных
                </a>
              </span>
            </label>
          </div>
          <button
            className="button"
            type="submit"
            disabled={
              registerPhone.isPending ||
              !profile.privacyPolicyAccepted ||
              !profile.personalDataConsentAccepted
            }
          >
            {registerPhone.isPending ? 'Создание…' : 'Создать аккаунт'}
          </button>
        </form>
      )}

      {currentError !== null && <p className="error">{errorMessage(currentError)}</p>}
    </section>
  )
}
