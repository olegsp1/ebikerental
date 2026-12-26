import { Link, Navigate } from 'react-router-dom'
import { AdminAdminsSection } from '../features/documents/AdminAdminsSection'
import { useAuth } from '../features/auth/authContext'

export function AdminAdminsPage() {
  const { isSuperAdmin } = useAuth()

  if (!isSuperAdmin) {
    return <Navigate to="/admin" replace />
  }

  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Администраторы</h1>
          <p className="muted">
            Список администраторов и создание менеджеров с доступом к документам и
            сделкам аренды.
          </p>
        </div>
        <Link className="button button--ghost" to="/admin">
          ← В админку
        </Link>
      </div>

      <AdminAdminsSection />
    </section>
  )
}
