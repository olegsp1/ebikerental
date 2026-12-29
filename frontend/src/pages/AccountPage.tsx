import { useQuery } from '@tanstack/react-query'
import { authApi } from '../api/auth'
import { ProfileEmailForm } from '../features/auth/ProfileEmailForm'
import { useAuth } from '../features/auth/authContext'
import { AccountDocumentsSection } from '../features/documents/AccountDocumentsSection'
import { AccountRentalsSection } from '../features/rentals/AccountRentalsSection'

export function AccountPage() {
  const { session } = useAuth()
  const { data: me } = useQuery({
    queryKey: ['auth', 'me'],
    queryFn: authApi.me,
  })

  return (
    <section>
      <p className="eyebrow">Личный кабинет</p>
      <h1>Аренда и платежи</h1>
      <p className="muted">Вы вошли как {session?.displayName}.</p>
      <div className="feature-grid">
        <article className="panel">
          <h2>Профиль</h2>
          <p>
            Телефон: <strong>{me?.phone ?? 'загрузка…'}</strong>
          </p>
          <p>
            Email: <strong>{me?.email ?? 'не указан'}</strong>
          </p>
          <p className="muted">Роль: клиент</p>
          {me ? (
            <ProfileEmailForm currentEmail={me.email} />
          ) : (
            <p className="muted">Загрузка настроек профиля…</p>
          )}
        </article>
        <article className="panel account-documents-panel">
          <h2>Документы</h2>
          <p className="muted">Договор, акты и подписанные PDF.</p>
          <AccountDocumentsSection />
        </article>
      </div>

      <section className="panel account-rentals">
        <h2>Аренда и платежи</h2>
        <p className="muted">
          Ссылка на оплату и QR-код доступны здесь же, что и у менеджера.
        </p>
        <AccountRentalsSection />
      </section>
    </section>
  )
}
