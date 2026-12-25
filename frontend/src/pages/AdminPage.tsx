import { Link } from 'react-router-dom'
import { useAuth } from '../features/auth/authContext'
import { AdminBikeRequestsSection } from '../features/bikeRequests/AdminBikeRequestsSection'
import { AdminAdminsSection } from '../features/documents/AdminAdminsSection'
import { AdminDocumentsSection } from '../features/documents/AdminDocumentsSection'
import { AdminPassportSection } from '../features/passport/AdminPassportSection'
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
            Смотрите заявки клиентов, оформляйте сделки аренды, проверяйте договоры
            и отправляйте их на подпись.
            {!isSuperAdmin &&
              ' Управление велосипедами и администраторами доступно главному администратору.'}
          </p>
        </div>
        <div className="actions">
          <Link className="button button--ghost" to="/admin/payments">
            Оплаты и чеки
          </Link>
          <Link className="button button--ghost" to="/admin/bikes">
            Велосипеды в системе
          </Link>
        </div>
      </div>

      <AdminBikeRequestsSection />

      <AdminRentalDealsSection />

      <AdminPassportSection />

      <AdminDocumentsSection />

      {isSuperAdmin && <AdminAdminsSection />}
    </section>
  )
}
