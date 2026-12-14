import { BikeCard } from '../features/bikes/BikeCard'
import { useAvailableBikes } from '../features/bikes/useBikes'

export function BikesPage() {
  const { data, isLoading, isError, error } = useAvailableBikes()

  return (
    <section>
      <div className="page-heading">
        <div>
          <p className="eyebrow">Каталог</p>
          <h1>Доступные электровелосипеды</h1>
        </div>
      </div>

      {isLoading && <p>Загрузка каталога…</p>}
      {isError && (
        <p className="error">
          Не удалось загрузить каталог:{' '}
          {error instanceof Error ? error.message : 'неизвестная ошибка'}
        </p>
      )}
      {!isLoading && !isError && data?.length === 0 && (
        <p className="muted">Пока нет доступных велосипедов.</p>
      )}
      {data && data.length > 0 && (
        <div className="bike-grid">
          {data.map((bike) => (
            <BikeCard key={bike.id} bike={bike} />
          ))}
        </div>
      )}
    </section>
  )
}
