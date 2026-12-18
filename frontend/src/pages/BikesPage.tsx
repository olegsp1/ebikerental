import { useState } from 'react'
import { BikeCard } from '../features/bikes/BikeCard'
import { statusLabels } from '../features/bikes/bikeDisplay'
import { useCatalogBikes } from '../features/bikes/useBikes'
import type { BikeStatus } from '../types/bike'

const statusOrder: BikeStatus[] = ['available', 'rented', 'service']
type CatalogFilter = 'all' | BikeStatus

const filters: Array<{ value: CatalogFilter; label: string }> = [
  { value: 'all', label: 'Все' },
  ...statusOrder.map((status) => ({ value: status, label: statusLabels[status] })),
]

function statusRank(status: BikeStatus): number {
  const rank = statusOrder.indexOf(status)
  return rank === -1 ? statusOrder.length : rank
}

export function BikesPage() {
  const { data, isLoading, isError, error } = useCatalogBikes()
  const [filter, setFilter] = useState<CatalogFilter>('all')

  const bikes = [...(data ?? [])].sort((a, b) => {
    const byStatus = statusRank(a.status) - statusRank(b.status)
    return byStatus !== 0 ? byStatus : a.name.localeCompare(b.name, 'ru')
  })
  const visibleBikes =
    filter === 'all' ? bikes : bikes.filter((bike) => bike.status === filter)

  return (
    <section>
      <div className="page-heading">
        <div>
          <p className="eyebrow">Каталог</p>
          <h1>Электровелосипеды</h1>
        </div>
      </div>

      {isLoading && <p>Загрузка каталога…</p>}
      {isError && (
        <p className="error">
          Не удалось загрузить каталог:{' '}
          {error instanceof Error ? error.message : 'неизвестная ошибка'}
        </p>
      )}
      {!isLoading && !isError && data && (
        <>
          <div className="catalog-filters" role="group" aria-label="Фильтр по статусу">
            {filters.map((item) => (
              <button
                key={item.value}
                type="button"
                className={
                  filter === item.value
                    ? 'filter-chip filter-chip--active'
                    : 'filter-chip'
                }
                aria-pressed={filter === item.value}
                onClick={() => setFilter(item.value)}
              >
                {item.label}
              </button>
            ))}
          </div>

          {bikes.length === 0 && <p className="muted">Пока нет велосипедов.</p>}
          {bikes.length > 0 && visibleBikes.length === 0 && (
            <p className="muted">Нет велосипедов с выбранным статусом.</p>
          )}
          {visibleBikes.length > 0 && (
            <div className="bike-grid">
              {visibleBikes.map((bike) => (
                <BikeCard key={bike.id} bike={bike} />
              ))}
            </div>
          )}
        </>
      )}
    </section>
  )
}
