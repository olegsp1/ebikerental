import { useState } from 'react'
import type { FormEvent } from 'react'
import { useLocation, useSearchParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { passportApi } from '../../api/passport'
import type { AdminUser } from '../../types/document'
import type {
  PassportData,
  SavePassportDataPayload,
} from '../../types/passport'

const emptyForm: SavePassportDataPayload = {
  series: '',
  number: '',
  issuedBy: '',
  issueDate: '',
  departmentCode: '',
  birthDate: '',
  registrationAddress: '',
  actualAddress: '',
}

const today = new Date().toISOString().slice(0, 10)

interface PassportLocationState {
  user?: AdminUser
}

export function AdminPassportSection() {
  const [searchParams] = useSearchParams()
  const location = useLocation()
  const requestedUserId = searchParams.get('userId')
  const locationUser = (location.state as PassportLocationState | null)?.user ?? null
  const requestedUserFromState =
    requestedUserId && locationUser?.id === requestedUserId ? locationUser : null

  const [userSearch, setUserSearch] = useState('')
  const [selectedUserOverride, setSelectedUserOverride] = useState<
    AdminUser | null | undefined
  >(undefined)

  const usersQuery = useQuery({
    queryKey: ['admin-users', userSearch],
    queryFn: () => passportApi.searchUsers(userSearch),
  })

  const requestedProfileQuery = useQuery({
    queryKey: ['admin', 'passport', requestedUserId],
    queryFn: () => passportApi.getForUser(requestedUserId!),
    enabled: Boolean(requestedUserId) && !requestedUserFromState,
  })

  const requestedProfile = requestedProfileQuery.data
  const requestedUser =
    requestedUserFromState ??
    (requestedUserId && requestedProfile
      ? {
          id: requestedProfile.userId,
          phone: requestedProfile.phone,
          fullName: requestedProfile.fullName,
          email: requestedProfile.email,
        }
      : null)
  const selectedUser =
    selectedUserOverride !== undefined ? selectedUserOverride : requestedUser

  const users = usersQuery.data ?? []
  const userOptions =
    selectedUser && !users.some((user) => user.id === selectedUser.id)
      ? [selectedUser, ...users]
      : users

  const passportQuery = useQuery({
    queryKey: ['admin', 'passport', selectedUser?.id],
    queryFn: () => passportApi.getForUser(selectedUser!.id),
    enabled: selectedUser !== null,
  })

  return (
    <section className="panel passport-section">
      <div>
        <p className="eyebrow">Персональные данные</p>
        <h2>Паспортные данные клиента</h2>
        <p className="muted">
          Выберите зарегистрированного клиента и заполните дату рождения и паспортные
          данные. Паспортные данные хранятся только в зашифрованном виде (AES-256-GCM);
          дата рождения и паспортные данные подставляются в договор аренды.
        </p>
      </div>

      <div className="form passport-form">
        <div className="form-grid">
          <label>
            Поиск пользователя
            <input
              value={userSearch}
              placeholder="ФИО, телефон или email"
              onChange={(event) => setUserSearch(event.target.value)}
            />
          </label>

          <label>
            Пользователь
            <select
              value={selectedUser?.id ?? ''}
              required
              onChange={(event) => {
                const user = userOptions.find(
                  (candidate) => candidate.id === event.target.value,
                )
                setSelectedUserOverride(user ?? null)
              }}
            >
              <option value="">Выберите пользователя</option>
              {userOptions.map((user) => (
                <option key={user.id} value={user.id}>
                  {user.fullName || user.phone} — {user.phone}
                </option>
              ))}
            </select>
          </label>
        </div>

        {usersQuery.isLoading && <p className="muted">Загружаем пользователей…</p>}
        {usersQuery.isError && (
          <p className="error">
            Не удалось загрузить пользователей:{' '}
            {usersQuery.error instanceof Error
              ? usersQuery.error.message
              : 'неизвестная ошибка'}
          </p>
        )}
        {!usersQuery.isLoading && !usersQuery.isError && users.length === 0 && (
          <p className="muted">
            Пользователи не найдены. Попробуйте другой запрос или очистите поиск.
          </p>
        )}

        {selectedUser && passportQuery.isLoading && (
          <p className="muted">Загружаем сохранённые паспортные данные…</p>
        )}
        {selectedUser && passportQuery.isError && (
          <p className="error">
            Не удалось загрузить паспортные данные:{' '}
            {passportQuery.error instanceof Error
              ? passportQuery.error.message
              : 'неизвестная ошибка'}
          </p>
        )}
        {selectedUser && passportQuery.data && (
          <PassportForm
            key={selectedUser.id}
            userId={selectedUser.id}
            initialBirthDate={passportQuery.data.birthDate}
            initialPassport={passportQuery.data.passport}
          />
        )}
      </div>
    </section>
  )
}

interface PassportFormProps {
  userId: string
  initialBirthDate: string | null
  initialPassport: PassportData | null
}

function PassportForm({
  userId,
  initialBirthDate,
  initialPassport,
}: PassportFormProps) {
  const queryClient = useQueryClient()
  const [form, setForm] = useState<SavePassportDataPayload>(() => ({
    ...emptyForm,
    ...(initialPassport
      ? {
          series: initialPassport.series,
          number: initialPassport.number,
          issuedBy: initialPassport.issuedBy,
          issueDate: initialPassport.issueDate,
          departmentCode: initialPassport.departmentCode,
          registrationAddress: initialPassport.registrationAddress ?? '',
          actualAddress: initialPassport.actualAddress ?? '',
        }
      : {}),
    birthDate: initialBirthDate ?? '',
  }))
  const [hasSavedData, setHasSavedData] = useState(initialPassport !== null)
  const [notice, setNotice] = useState<string | null>(null)

  const saveMutation = useMutation({
    mutationFn: (payload: SavePassportDataPayload) =>
      passportApi.save(userId, payload),
    onMutate: () => setNotice(null),
    onSuccess: (profile) => {
      queryClient.setQueryData(['admin', 'passport', profile.userId], profile)
      setHasSavedData(profile.hasPassportData)
      setNotice('Дата рождения и паспортные данные сохранены.')
    },
  })

  function updateField(field: keyof SavePassportDataPayload, value: string) {
    setForm((current) => ({ ...current, [field]: value }))
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    saveMutation.mutate(form)
  }

  const saveError = saveMutation.error

  return (
    <form className="form" onSubmit={handleSubmit}>
      <p className="muted">
        {hasSavedData
          ? 'Данные уже сохранены — их можно изменить и сохранить заново.'
          : 'Для выбранного пользователя паспортные данные ещё не заполнены.'}
      </p>

      <div className="form-grid">
        <label>
          Дата рождения
          <input
            type="date"
            value={form.birthDate}
            required
            min="1900-01-01"
            max={today}
            onChange={(event) => updateField('birthDate', event.target.value)}
          />
        </label>

        <label>
          Серия
          <input
            value={form.series}
            required
            inputMode="numeric"
            autoComplete="off"
            maxLength={4}
            pattern="[0-9]{4}"
            placeholder="1234"
            onChange={(event) => updateField('series', event.target.value)}
          />
        </label>

        <label>
          Номер
          <input
            value={form.number}
            required
            inputMode="numeric"
            autoComplete="off"
            maxLength={6}
            pattern="[0-9]{6}"
            placeholder="567890"
            onChange={(event) => updateField('number', event.target.value)}
          />
        </label>

        <label>
          Дата выдачи
          <input
            type="date"
            value={form.issueDate}
            required
            max={today}
            onChange={(event) => updateField('issueDate', event.target.value)}
          />
        </label>

        <label>
          Код подразделения
          <input
            value={form.departmentCode}
            required
            autoComplete="off"
            maxLength={7}
            pattern="[0-9]{3}-?[0-9]{3}"
            placeholder="770-001"
            onChange={(event) => updateField('departmentCode', event.target.value)}
          />
        </label>

        <label className="field-wide">
          Кем выдан
          <input
            value={form.issuedBy}
            required
            autoComplete="off"
            maxLength={255}
            placeholder="Например, ОВД района Тверское г. Москвы"
            onChange={(event) => updateField('issuedBy', event.target.value)}
          />
        </label>

        <label className="field-wide">
          Адрес регистрации
          <input
            value={form.registrationAddress}
            autoComplete="off"
            maxLength={255}
            placeholder="г. Чебоксары, ул. Ленина, д. 1, кв. 2"
            onChange={(event) =>
              updateField('registrationAddress', event.target.value)
            }
          />
        </label>

        <label className="field-wide">
          Фактическое место проживания
          <input
            value={form.actualAddress}
            autoComplete="off"
            maxLength={255}
            placeholder="Оставьте пустым, если совпадает с адресом регистрации"
            onChange={(event) => updateField('actualAddress', event.target.value)}
          />
        </label>
      </div>

      <div className="actions">
        <button className="button" type="submit" disabled={saveMutation.isPending}>
          {saveMutation.isPending
            ? 'Сохранение…'
            : hasSavedData
              ? 'Обновить паспортные данные'
              : 'Сохранить паспортные данные'}
        </button>
      </div>

      {saveError && (
        <p className="error">
          {saveError instanceof Error ? saveError.message : 'Неизвестная ошибка'}
        </p>
      )}
      {notice && <p className="success">{notice}</p>}
    </form>
  )
}
