import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { BrandMark } from '../components/BrandMark'
import { BikeCard } from '../features/bikes/BikeCard'
import { BikeModelCard } from '../features/bikes/BikeModelCard'
import type { BikeModelGroup } from '../features/bikes/BikeModelCard'
import { statusLabels } from '../features/bikes/bikeDisplay'
import { useCatalogBikes } from '../features/bikes/useBikes'
import type { Bike, BikeStatus } from '../types/bike'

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

function sortBikes(bikes: Bike[]): Bike[] {
  return [...bikes].sort((a, b) => {
    const byStatus = statusRank(a.status) - statusRank(b.status)
    return byStatus !== 0 ? byStatus : a.name.localeCompare(b.name, 'ru')
  })
}

function groupBikesByModel(bikes: Bike[]): BikeModelGroup[] {
  const groups = new Map<string, BikeModelGroup>()

  for (const bike of bikes) {
    const name = bike.name.trim() || 'Без названия'
    const key = name.toLocaleLowerCase('ru')
    const group = groups.get(key)
    if (group) {
      group.bikes.push(bike)
    } else {
      groups.set(key, { key, name, bikes: [bike] })
    }
  }

  return [...groups.values()].sort((a, b) => {
    const aHasAvailable = a.bikes.some((bike) => bike.status === 'available') ? 0 : 1
    const bHasAvailable = b.bikes.some((bike) => bike.status === 'available') ? 0 : 1
    return aHasAvailable - bHasAvailable || a.name.localeCompare(b.name, 'ru')
  })
}

export function BikesPage() {
  const { data, isLoading, isError, error } = useCatalogBikes()
  const [filter, setFilter] = useState<CatalogFilter>('all')
  const [searchParams] = useSearchParams()

  const selectedModelKey = searchParams.get('model')
  const bikes = sortBikes(data ?? [])
  const models = groupBikesByModel(bikes)
  const selectedModel = selectedModelKey
    ? models.find((model) => model.key === selectedModelKey)
    : undefined

  const visibleModels =
    filter === 'all'
      ? models
      : models.filter((model) =>
          model.bikes.some((bike) => bike.status === filter),
        )
  const visibleModelBikes = selectedModel
    ? filter === 'all'
      ? selectedModel.bikes
      : selectedModel.bikes.filter((bike) => bike.status === filter)
    : []

  return (
    <div className="catalog-page">
      <section className="catalog-hero">
        <div className="page-width">
          {selectedModel && (
            <Link className="catalog-back" to="/bikes">
              ← Все модели
            </Link>
          )}
          <div className="catalog-hero__inner">
            <div className="catalog-hero__brand">
              <BrandMark className="brand-mark--hero-sm" />
            </div>
            <div className="catalog-hero__copy">
              <p className="eyebrow">{selectedModel ? 'Модель' : 'Каталог'}</p>
              <h1 className={selectedModel ? undefined : 'catalog-hero__title--wide'}>
                {selectedModel ? selectedModel.name : 'Электровелосипеды'}
              </h1>
              <p className="lead">
                {selectedModel
                  ? 'Все велосипеды выбранной модели, их наличие и стоимость аренды.'
                  : 'Выберите модель, чтобы посмотреть конкретные электровелосипеды.'}
              </p>
            </div>
          </div>
        </div>
      </section>

      <section className="catalog-band">
        <div className="page-width">
          <div className="catalog-panel">
            <div className="catalog-panel__header">
              <h2 className="catalog-panel__title">
                {selectedModel ? 'Велосипеды' : 'Модели'}
              </h2>
              <div
                className="catalog-filters"
                role="group"
                aria-label="Фильтр по статусу"
              >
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
            </div>

            {isLoading && (
              <p className="catalog-state">Загрузка каталога…</p>
            )}
            {isError && (
              <p className="catalog-state catalog-state--error">
                Не удалось загрузить каталог:{' '}
                {error instanceof Error ? error.message : 'неизвестная ошибка'}
              </p>
            )}
            {!isLoading && !isError && data && (
              <>
                {selectedModelKey && !selectedModel && (
                  <div className="catalog-state">
                    <p>Модель не найдена.</p>
                    <p>
                      <Link className="button button--ghost" to="/bikes">
                        Все модели
                      </Link>
                    </p>
                  </div>
                )}

                {!selectedModelKey && (
                  <>
                    {models.length === 0 && (
                      <p className="catalog-state">Пока нет велосипедов.</p>
                    )}
                    {models.length > 0 && visibleModels.length === 0 && (
                      <p className="catalog-state">
                        Нет моделей с велосипедами в выбранном статусе.
                      </p>
                    )}
                    {visibleModels.length > 0 && (
                      <div className="bike-grid">
                        {visibleModels.map((model) => (
                          <BikeModelCard key={model.key} model={model} />
                        ))}
                      </div>
                    )}
                  </>
                )}

                {selectedModel && (
                  <>
                    {visibleModelBikes.length === 0 ? (
                      <p className="catalog-state">
                        Нет велосипедов этой модели с выбранным статусом.
                      </p>
                    ) : (
                      <div className="bike-grid">
                        {visibleModelBikes.map((bike) => (
                          <BikeCard key={bike.id} bike={bike} />
                        ))}
                      </div>
                    )}
                  </>
                )}
              </>
            )}
          </div>
        </div>
      </section>
    </div>
  )
}
