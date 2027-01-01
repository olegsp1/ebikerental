import { useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { documentsApi } from '../../api/documents'
import type { AdminUser, DocumentKind } from '../../types/document'
import { AdminDocumentsList } from './AdminDocumentsList'

const kindOptions: Array<{ value: DocumentKind; label: string }> = [
  { value: 'rental_contract', label: 'Договор аренды' },
  { value: 'handover_act', label: 'Акт передачи' },
  { value: 'return_act', label: 'Акт возврата' },
  { value: 'additional_agreement', label: 'Дополнительное соглашение' },
  { value: 'parental_consent', label: 'Согласие законного представителя' },
]

export function AdminDocumentsSection() {
  const queryClient = useQueryClient()
  const [userSearch, setUserSearch] = useState('')
  const [selectedUser, setSelectedUser] = useState<AdminUser | null>(null)
  const [kind, setKind] = useState<DocumentKind>('rental_contract')
  const [file, setFile] = useState<File | null>(null)
  const [fileInputKey, setFileInputKey] = useState(0)
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )

  const usersQuery = useQuery({
    queryKey: ['admin-users', userSearch],
    queryFn: () => documentsApi.searchUsers(userSearch),
  })

  const users = usersQuery.data ?? []
  const userOptions =
    selectedUser && !users.some((user) => user.id === selectedUser.id)
      ? [selectedUser, ...users]
      : users

  const createMutation = useMutation({
    mutationFn: documentsApi.create,
    onMutate: () => setNotice(null),
    onSuccess: () => {
      setFile(null)
      setFileInputKey((value) => value + 1)
      setNotice({
        tone: 'success',
        text: 'Документ отправлен на подпись через Подпислон.',
      })
      void queryClient.invalidateQueries({ queryKey: ['admin', 'documents'] })
    },
  })

  function handleFile(event: ChangeEvent<HTMLInputElement>) {
    setFile(event.target.files?.[0] ?? null)
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    if (!selectedUser || !file) {
      return
    }

    createMutation.mutate({ userId: selectedUser.id, kind, file })
  }

  const error = createMutation.error

  return (
    <section className="panel documents-section">
      <div>
        <p className="eyebrow">Электронные документы</p>
        <h2>Подписание через Подпислон</h2>
        <p className="muted">
          Загрузите PDF и выберите зарегистрированного пользователя. Подпислон отправит
          ему SMS со ссылкой на подпись, а результат сохранится в базе.
        </p>
      </div>

      <form className="form documents-form" onSubmit={handleSubmit}>
        <div className="form-grid">
          <label>
            Поиск пользователя
            <input
              value={userSearch}
              placeholder="Телефон или ФИО"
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
                setSelectedUser(user ?? null)
              }}
            >
              <option value="">Выберите пользователя</option>
              {userOptions.map((user) => (
                <option key={user.id} value={user.id}>
                  {user.fullName || user.phone} · {user.phone}
                </option>
              ))}
            </select>
          </label>

          <label>
            Тип документа
            <select
              value={kind}
              onChange={(event) => setKind(event.target.value as DocumentKind)}
            >
              {kindOptions.map((option) => (
                <option key={option.value} value={option.value}>
                  {option.label}
                </option>
              ))}
            </select>
          </label>

          <label>
            PDF-документ
            <input
              key={fileInputKey}
              type="file"
              accept="application/pdf"
              required
              onChange={handleFile}
            />
          </label>
        </div>

        {usersQuery.isLoading && <p className="muted">Загрузка пользователей…</p>}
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
            Пользователи не найдены. Клиент должен сначала зарегистрироваться по телефону.
          </p>
        )}

        <div className="actions">
          <button
            className="button"
            type="submit"
            disabled={createMutation.isPending || !selectedUser || !file}
          >
            {createMutation.isPending ? 'Отправка…' : 'Отправить на подпись'}
          </button>
        </div>

        {error && (
          <p className="error">
            {error instanceof Error ? error.message : 'Неизвестная ошибка'}
          </p>
        )}
        {notice && (
          <p className={notice.tone === 'success' ? 'success' : 'error'}>
            {notice.text}
          </p>
        )}
      </form>

      <div className="page-heading">
        <h3>Отправленные документы</h3>
        <Link className="button button--ghost" to="/admin/documents/hidden">
          Скрытые договоры
        </Link>
      </div>

      <AdminDocumentsList />
    </section>
  )
}
