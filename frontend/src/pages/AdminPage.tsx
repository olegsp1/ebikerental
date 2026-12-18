import { Link } from 'react-router-dom'
import { useAuth } from '../features/auth/authContext'
import { AdminAdminsSection } from '../features/documents/AdminAdminsSection'
import { AdminDocumentsSection } from '../features/documents/AdminDocumentsSection'
import { AdminRentalDealsSection } from '../features/rentals/AdminRentalDealsSection'

export function AdminPage() {
  const { isSuperAdmin } = useAuth()

  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Аренда и документы</h1>
          <p className="muted">
            Оформляйте сделки аренды, проверяйте договоры и отправляйте их на подпись.
            {!isSuperAdmin &&
              ' Управление велосипедами и администраторами доступно главному администратору.'}
          </p>
        </div>
        <Link className="button button--ghost" to="/admin/bikes">
          Велосипеды в системе
        </Link>
      </div>

      <AdminRentalDealsSection />

      <AdminDocumentsSection />

      {isSuperAdmin && <AdminAdminsSection />}
    </section>
  )
}
