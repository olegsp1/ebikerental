import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { BikeListRow } from './BikeCard'
import { BikeModelCard } from './BikeModelCard'
import type { BikeModelGroup } from './BikeModelCard'
import { statusLabels } from './bikeDisplay'
import { useCatalogBikes } from './useBikes'
import type { Bike, BikeStatus } from '../../types/bike'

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
    const key = bike.modelId
    const name = bike.modelName.trim() || 'Без названия'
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
    return (
      aHasAvailable - bHasAvailable ||
      a.name.localeCompare(b.name, 'ru') ||
      a.key.localeCompare(b.key)
    )
  })
}

export function CatalogSection() {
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
    <section
      id="catalog"
      className="catalog-band catalog-band--home"
      aria-label="Каталог электровелосипедов"
    >
      <div className="page-width">
        <div className="catalog-panel">
          <div className="catalog-panel__header">
            <div className="catalog-panel__heading">
              {selectedModel && (
                <Link className="catalog-back" to="/">
                  ← Все модели
                </Link>
              )}
              <h2 className="catalog-panel__title">
                {selectedModel ? selectedModel.name : 'Модели'}
              </h2>
            </div>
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

          {isLoading && <p className="catalog-state">Загрузка каталога…</p>}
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
                    <Link className="button button--ghost" to="/">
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
                    <div className="bike-list">
                      {visibleModelBikes.map((bike) => (
                        <BikeListRow key={bike.id} bike={bike} />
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
  )
}
