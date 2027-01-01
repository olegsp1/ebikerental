import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { batteriesApi } from '../../api/batteries'
import { formatRubles } from '../bikes/bikeDisplay'
import { useAuth } from '../auth/authContext'
import { useAdminBatteries } from './useBatteries'
import type { Battery, SaveBatteryPayload } from '../../types/battery'

interface BatteryFormState {
  brand: string
  name: string
  number: string
  type: string
  compatibleModels: string
  dailyPriceRub: string
  valueRub: string
  lossPenaltyRub: string
  isActive: boolean
}

const emptyForm: BatteryFormState = {
  brand: '',
  name: '',
  number: '',
  type: '',
  compatibleModels: '',
  dailyPriceRub: '0',
  valueRub: '0',
  lossPenaltyRub: '0',
  isActive: true,
}

function batteryToForm(battery: Battery): BatteryFormState {
  return {
    brand: battery.brand,
    name: battery.name,
    number: battery.number,
    type: battery.type,
    compatibleModels: battery.compatibleModels,
    dailyPriceRub: (battery.dailyPriceKop / 100).toString(),
    valueRub: (battery.valueKop / 100).toString(),
    lossPenaltyRub: (battery.lossPenaltyKop / 100).toString(),
    isActive: battery.isActive,
  }
}

export function AdminBatteriesSection() {
  const queryClient = useQueryClient()
  const { isSuperAdmin } = useAuth()
  const { data: batteries, isLoading, isError, error } = useAdminBatteries(true)
  const [formOpen, setFormOpen] = useState(false)
  const [form, setForm] = useState(emptyForm)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )

  const editingBattery = editingId
    ? batteries?.find((battery) => battery.id === editingId)
    : undefined

  const saveMutation = useMutation({
    mutationFn: ({ id, payload }: { id: string | null; payload: SaveBatteryPayload }) =>
      id ? batteriesApi.update(id, payload) : batteriesApi.create(payload),
    onMutate: () => setNotice(null),
    onSuccess: () => {
      closeForm()
      setNotice({ tone: 'success', text: 'Аккумулятор сохранён.' })
      void queryClient.invalidateQueries({ queryKey: ['batteries'] })
    },
  })

  const deleteMutation = useMutation({
    mutationFn: (id: string) => batteriesApi.remove(id),
    onMutate: () => setNotice(null),
    onSuccess: (_data, id) => {
      if (editingId === id) {
        closeForm()
      }
      setNotice({ tone: 'success', text: 'Аккумулятор удалён.' })
      void queryClient.invalidateQueries({ queryKey: ['batteries'] })
    },
    onError: (mutationError) => {
      setNotice({
        tone: 'error',
        text: `Не удалось удалить аккумулятор: ${
          mutationError instanceof Error ? mutationError.message : 'неизвестная ошибка'
        }`,
      })
    },
  })

  function closeForm() {
    setEditingId(null)
    setForm(emptyForm)
    setFormOpen(false)
  }

  function startCreate() {
    setEditingId(null)
    setForm(emptyForm)
    setNotice(null)
    setFormOpen(true)
  }

  function startEdit(battery: Battery) {
    setEditingId(battery.id)
    setForm(batteryToForm(battery))
    setNotice(null)
    setFormOpen(true)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const payload: SaveBatteryPayload = {
      brand: form.brand.trim(),
      name: form.name.trim(),
      number: form.number.trim(),
      type: form.type.trim(),
      compatibleModels: form.compatibleModels.trim(),
      dailyPriceKop: Math.round(Number(form.dailyPriceRub || '0') * 100),
      valueKop: Math.round(Number(form.valueRub || '0') * 100),
      lossPenaltyKop: Math.round(Number(form.lossPenaltyRub || '0') * 100),
      isActive: form.isActive,
    }

    saveMutation.mutate({ id: editingId, payload })
  }

  function handleDelete(battery: Battery) {
    if (
      !window.confirm(
        `Удалить аккумулятор «${battery.brand} ${battery.name}»? Это действие нельзя отменить.`,
      )
    ) {
      return
    }

    deleteMutation.mutate(battery.id)
  }

  return (
    <>
      {!isSuperAdmin && (
        <p className="muted">
          Просмотр доступен всем администраторам; добавлять, изменять и удалять
          аккумуляторы может только главный администратор.
        </p>
      )}

      {notice && (
        <p className={notice.tone === 'success' ? 'success' : 'error'}>{notice.text}</p>
      )}

      {isSuperAdmin && formOpen && (
        <form className="form panel" onSubmit={handleSubmit}>
          <div>
            <p className="eyebrow">
              {editingId ? 'Редактирование' : 'Новый аккумулятор'}
            </p>
            <h2>
              {editingId
                ? `Редактировать: ${editingBattery?.brand ?? ''} ${editingBattery?.name ?? ''}`.trim()
                : 'Добавить аккумулятор'}
            </h2>
            <p className="muted">
              Цена за сутки увеличивает стоимость аренды, если аккумулятор выбран в
              сделке. Оценочная стоимость и штраф при потере печатаются в подписке
              (стр. 3) акта приёма-передачи. Цены указываются в рублях, в базе они
              хранятся в копейках.
            </p>
          </div>

          <div className="form-grid">
            <label>
              Марка
              <input
                value={form.brand}
                required
                maxLength={100}
                placeholder="Elvira"
                onChange={(event) =>
                  setForm((current) => ({ ...current, brand: event.target.value }))
                }
              />
            </label>

            <label>
              Модель
              <input
                value={form.name}
                required
                maxLength={100}
                placeholder="48V 12Ah"
                onChange={(event) =>
                  setForm((current) => ({ ...current, name: event.target.value }))
                }
              />
            </label>

            <label>
              Номер
              <input
                value={form.number}
                maxLength={100}
                placeholder="АКБ-001"
                onChange={(event) =>
                  setForm((current) => ({ ...current, number: event.target.value }))
                }
              />
            </label>

            <label>
              Тип
              <input
                value={form.type}
                maxLength={100}
                placeholder="Li-ion"
                onChange={(event) =>
                  setForm((current) => ({ ...current, type: event.target.value }))
                }
              />
            </label>

            <label className="field-wide">
              Подходящие модели велосипедов
              <input
                value={form.compatibleModels}
                required
                maxLength={200}
                placeholder="Elvira City 26, Elvira Cargo"
                onChange={(event) =>
                  setForm((current) => ({
                    ...current,
                    compatibleModels: event.target.value,
                  }))
                }
              />
            </label>

            <label>
              Цена аренды в день, ₽
              <input
                type="number"
                step="0.01"
                min="0"
                value={form.dailyPriceRub}
                required
                onChange={(event) =>
                  setForm((current) => ({
                    ...current,
                    dailyPriceRub: event.target.value,
                  }))
                }
              />
            </label>

            <label>
              Оценочная стоимость, ₽
              <input
                type="number"
                step="0.01"
                min="0"
                value={form.valueRub}
                required
                onChange={(event) =>
                  setForm((current) => ({ ...current, valueRub: event.target.value }))
                }
              />
            </label>

            <label>
              Штраф при потере аккумулятора, ₽
              <input
                type="number"
                step="0.01"
                min="0"
                value={form.lossPenaltyRub}
                required
                onChange={(event) =>
                  setForm((current) => ({
                    ...current,
                    lossPenaltyRub: event.target.value,
                  }))
                }
              />
            </label>

            <label className="checkbox-field">
              <input
                type="checkbox"
                checked={form.isActive}
                onChange={(event) =>
                  setForm((current) => ({
                    ...current,
                    isActive: event.target.checked,
                  }))
                }
              />
              Доступен для выбора в сделках
            </label>
          </div>

          <div className="actions">
            <button className="button" type="submit" disabled={saveMutation.isPending}>
              {saveMutation.isPending
                ? 'Сохранение…'
                : editingId
                  ? 'Сохранить изменения'
                  : 'Добавить аккумулятор'}
            </button>
            <button className="button button--ghost" type="button" onClick={closeForm}>
              {editingId ? 'Отменить редактирование' : 'Закрыть'}
            </button>
          </div>

          {saveMutation.isError && (
            <p className="error">
              Не удалось сохранить:{' '}
              {saveMutation.error instanceof Error
                ? saveMutation.error.message
                : 'неизвестная ошибка'}
            </p>
          )}
        </form>
      )}

      <section className="panel">
        <div className="page-heading">
          <div>
            <h2>Аккумуляторы</h2>
            {!isSuperAdmin && <span className="muted">Только просмотр</span>}
          </div>
          {isSuperAdmin && !formOpen && (
            <button className="button" type="button" onClick={startCreate}>
              Добавить аккумулятор
            </button>
          )}
        </div>

        {isLoading && <p className="muted">Загрузка…</p>}
        {isError && (
          <p className="error">
            Не удалось загрузить аккумуляторы:{' '}
            {error instanceof Error ? error.message : 'неизвестная ошибка'}
          </p>
        )}
        {!isLoading && !isError && batteries?.length === 0 && (
          <p className="muted">Пока нет аккумуляторов.</p>
        )}

        <div className="battery-list">
          {batteries?.map((battery) => (
            <article key={battery.id} className="battery-row">
              <div className="battery-row__info">
                <strong>
                  {battery.brand} {battery.name}
                  {!battery.isActive && (
                    <span className="badge badge--service"> недоступен</span>
                  )}
                </strong>
                {(battery.number || battery.type) && (
                  <span className="muted">
                    {battery.number && `Номер: ${battery.number}`}
                    {battery.number && battery.type && ' · '}
                    {battery.type && `Тип: ${battery.type}`}
                  </span>
                )}
                <span className="muted">
                  Подходит для: {battery.compatibleModels}
                </span>
                <span className="muted">
                  Аренда: {formatRubles(battery.dailyPriceKop)} / день · Оценочная
                  стоимость: {formatRubles(battery.valueKop)} · Штраф при потере:{' '}
                  {formatRubles(battery.lossPenaltyKop)}
                </span>
              </div>

              {isSuperAdmin && (
                <div className="battery-row__actions">
                  <button
                    className="button button--ghost"
                    type="button"
                    onClick={() => startEdit(battery)}
                  >
                    Редактировать
                  </button>
                  <button
                    className="button button--danger"
                    type="button"
                    disabled={deleteMutation.isPending}
                    onClick={() => handleDelete(battery)}
                  >
                    Удалить
                  </button>
                </div>
              )}
            </article>
          ))}
        </div>
      </section>
    </>
  )
}
