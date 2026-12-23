import { Link } from 'react-router-dom'
import { AdminBatteriesSection } from '../features/batteries/AdminBatteriesSection'
import { AdminBikeModelsSection } from '../features/bikes/AdminBikeModelsSection'
import { AdminBikesSection } from '../features/bikes/AdminBikesSection'

/**
 * Separate admin page for the fleet: edit bikes, change availability, delete bikes
 * without rental history and inspect current/past rentals for each bike.
 */
export function AdminBikesPage() {
  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Велосипеды в системе</h1>
          <p className="muted">
            Создавайте папки моделей для каталога, редактируйте карточки, меняйте статус
            и удаляйте велосипеды без аренд. Здесь же видно, кто и на какие даты арендует
            велосипед, и ведётся склад аккумуляторов.
          </p>
        </div>
        <Link className="button button--ghost" to="/admin">
          ← В админку
        </Link>
      </div>

      <AdminBikeModelsSection />

      <AdminBikesSection />

      <AdminBatteriesSection />
    </section>
  )
}
