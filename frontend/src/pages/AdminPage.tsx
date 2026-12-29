import { Link } from 'react-router-dom'
import { useAuth } from '../features/auth/authContext'
import { AdminServicesSection } from '../features/services/AdminServicesSection'

const adminPanels = [
  {
    to: '/admin/payments',
    title: 'Оплаты и чеки',
    description:
      'Все платежи по арендам, загрузка чеков и отправка их клиентам на email.',
  },
  {
    to: '/admin/bikes',
    title: 'Велосипеды в системе',
    description:
      'Папки моделей, карточки велосипедов, статусы, аккумуляторы и история аренд.',
  },
  {
    to: '/admin/bike-requests',
    title: 'Заявки на велосипеды',
    description: 'Заявки клиентов со страниц велосипедов и их удаление.',
  },
  {
    to: '/admin/rentals',
    title: 'Сделки аренды',
    description:
      'Оформление аренды, договоры и акты, оплата, продление и возврат имущества.',
  },
  {
    to: '/admin/passport',
    title: 'Персональные данные',
    description:
      'Дата рождения и паспортные данные клиента в зашифрованном виде.',
  },
  {
    to: '/admin/documents',
    title: 'Электронные документы',
    description:
      'Отправка PDF на подпись через Подпислон и список отправленных документов.',
  },
  {
    to: '/admin/admins',
    title: 'Администраторы',
    description: 'Список администраторов и создание менеджеров.',
    superAdminOnly: true,
  },
]

export function AdminPage() {
  const { isSuperAdmin } = useAuth()
  const panels = adminPanels.filter(
    (panel) => !panel.superAdminOnly || isSuperAdmin,
  )

  return (
    <section className="admin-layout">
      <div className="page-heading">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Админка</h1>
          <p className="muted">
            Выберите раздел для работы. Те же пункты доступны в выпадающем меню при
            наведении на «Админка» в верхней навигации.
            {!isSuperAdmin &&
              ' Управление администраторами доступно только главному администратору.'}
          </p>
        </div>
      </div>

      <div className="admin-panel-grid">
        {panels.map((panel) => (
          <Link key={panel.to} to={panel.to} className="admin-panel-card panel">
            <h2>{panel.title}</h2>
            <p className="muted">{panel.description}</p>
            <span className="admin-panel-card__link">Открыть раздел →</span>
          </Link>
        ))}
      </div>

      <AdminServicesSection />
    </section>
  )
}
