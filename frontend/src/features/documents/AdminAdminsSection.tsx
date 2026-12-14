import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { adminsApi } from '../../api/admins'
import type { AdminAccount, AdminStatus } from '../../types/admin'
import type { AdminRole } from '../../types/auth'

const roleLabels: Record<AdminRole, string> = {
  admin: 'Главный админ',
  manager: 'Менеджер (документы)',
}

const statusLabels: Record<AdminStatus, string> = {
  active: 'Активен',
  blocked: 'Заблокирован',
}

function formatDate(value: string | null): string {
  if (!value) {
    return '—'
  }

  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('ru-RU')
}

export function AdminAdminsSection() {
  const queryClient = useQueryClient()
  const [form, setForm] = useState({ login: '', password: '' })
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )

  const adminsQuery = useQuery({
    queryKey: ['admin-accounts'],
    queryFn: adminsApi.list,
  })

  const createMutation = useMutation({
    mutationFn: () => adminsApi.create(form.login, form.password),
    onMutate: () => setNotice(null),
    onSuccess: (admin: AdminAccount) => {
      setForm({ login: '', password: '' })
      setNotice({
        tone: 'success',
        text: `Администратор «${admin.login}» создан. Он может только подписывать документы.`,
      })
      void queryClient.invalidateQueries({ queryKey: ['admin-accounts'] })
    },
  })

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    createMutation.mutate()
  }

  return (
    <section className="panel documents-section">
      <div>
        <p className="eyebrow">Администраторы</p>
        <h2>Управление доступом</h2>
        <p className="muted">
          Новые администраторы получают доступ только к подписанию документов. Полные
          права есть только у главного администратора.
        </p>
      </div>

      <form className="form documents-form" onSubmit={handleSubmit}>
        <div className="form-grid">
          <label>
            Логин
            <input
              value={form.login}
              placeholder="manager"
              autoComplete="off"
              minLength={3}
              maxLength={64}
              required
              onChange={(event) =>
                setForm((current) => ({ ...current, login: event.target.value }))
              }
            />
          </label>
          <label>
            Пароль
            <input
              type="password"
              value={form.password}
              placeholder="Минимум 8 символов, буква и цифра"
              autoComplete="new-password"
              minLength={8}
              maxLength={128}
              required
              onChange={(event) =>
                setForm((current) => ({ ...current, password: event.target.value }))
              }
            />
          </label>
        </div>

        <div className="actions">
          <button className="button" type="submit" disabled={createMutation.isPending}>
            {createMutation.isPending ? 'Создание…' : 'Создать администратора'}
          </button>
        </div>

        {createMutation.error && (
          <p className="error">
            {createMutation.error instanceof Error
              ? createMutation.error.message
              : 'Неизвестная ошибка'}
          </p>
        )}
        {notice && (
          <p className={notice.tone === 'success' ? 'success' : 'error'}>{notice.text}</p>
        )}
      </form>

      <div className="page-heading">
        <h3>Список администраторов</h3>
        {adminsQuery.isLoading && <span className="muted">Загрузка…</span>}
      </div>

      {adminsQuery.isError && (
        <p className="error">
          Не удалось загрузить администраторов:{' '}
          {adminsQuery.error instanceof Error
            ? adminsQuery.error.message
            : 'неизвестная ошибка'}
        </p>
      )}

      <div className="admin-document-list">
        {adminsQuery.data?.map((admin) => (
          <article key={admin.id} className="admin-document-row">
            <div className="admin-document-row__info">
              <strong>{admin.login}</strong>
              <span className="muted">
                {roleLabels[admin.role]} · {statusLabels[admin.status]}
              </span>
              <span className="muted">
                Создан: {formatDate(admin.createdAt)} · Вход:{' '}
                {formatDate(admin.lastLoginAt)}
              </span>
            </div>
            <span
              className={
                admin.role === 'admin'
                  ? 'status-badge status-badge--signed'
                  : 'status-badge status-badge--draft'
              }
            >
              {admin.role === 'admin' ? 'Полный доступ' : 'Документы'}
            </span>
          </article>
        ))}
      </div>
    </section>
  )
}
