import { Link } from 'react-router-dom'
import { AdminBikeRequestsSection } from '../features/bikeRequests/AdminBikeRequestsSection'

export function AdminBikeRequestsPage() {
  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Заявки на велосипеды</h1>
          <p className="muted">
            Все заявки клиентов со страниц велосипедов. Нажмите «Оформить», чтобы
            перейти к сделке аренды с подставленными клиентом, велосипедом и сроком,
            или удалите заявку.
          </p>
        </div>
        <Link className="button button--ghost" to="/admin">
          ← В админку
        </Link>
      </div>

      <AdminBikeRequestsSection />
    </section>
  )
}
