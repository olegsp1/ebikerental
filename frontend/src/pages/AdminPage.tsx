import { useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { bikesApi } from '../api/bikes'
import { formatRubles, statusLabels } from '../features/bikes/bikeDisplay'
import { useAdminBikes } from '../features/bikes/useBikes'
import { useAuth } from '../features/auth/authContext'
import { AdminAdminsSection } from '../features/documents/AdminAdminsSection'
import { AdminDocumentsSection } from '../features/documents/AdminDocumentsSection'
import { AdminRentalDealsSection } from '../features/rentals/AdminRentalDealsSection'
import type { Bike, BikeStatus, CreateBikePayload } from '../types/bike'

interface BikeFormState {
  name: string
  inventoryNo: string
  serialNo: string
  wheelSizeIn: string
  brakes: string
  drive: string
  maxSpeedKmh: string
  battery: string
  batteryCells: string
  fullChargeHours: string
  rangeTwoBatteriesKm: string
  weightWithoutBatteryKg: string
  weightWithBatteryKg: string
  maxLoadKg: string
  ingressProtection: string
  standType: string
  description: string
  countryOfOrigin: string
  warrantyInfo: string
  serviceLife: string
  safetyRules: string
  weeklyPriceRub: string
  depositRub: string
  status: BikeStatus
}

const emptyForm: BikeFormState = {
  name: '',
  inventoryNo: '',
  serialNo: '',
  wheelSizeIn: '',
  brakes: '',
  drive: '',
  maxSpeedKmh: '',
  battery: '',
  batteryCells: '',
  fullChargeHours: '',
  rangeTwoBatteriesKm: '',
  weightWithoutBatteryKg: '',
  weightWithBatteryKg: '',
  maxLoadKg: '',
  ingressProtection: '',
  standType: '',
  description: '',
  countryOfOrigin: '',
  warrantyInfo: '',
  serviceLife: '',
  safetyRules: '',
  weeklyPriceRub: '3500',
  depositRub: '5000',
  status: 'available',
}

function toNumberOrNull(value: string): number | null {
  const trimmed = value.trim()
  if (!trimmed) {
    return null
  }

  const parsed = Number(trimmed)
  return Number.isFinite(parsed) ? parsed : null
}

function bikeToForm(bike: Bike): BikeFormState {
  return {
    name: bike.name,
    inventoryNo: bike.inventoryNo,
    serialNo: bike.serialNo ?? '',
    wheelSizeIn: bike.wheelSizeIn?.toString() ?? '',
    brakes: bike.brakes ?? '',
    drive: bike.drive ?? '',
    maxSpeedKmh: bike.maxSpeedKmh?.toString() ?? '',
    battery: bike.battery ?? '',
    batteryCells: bike.batteryCells ?? '',
    fullChargeHours: bike.fullChargeHours?.toString() ?? '',
    rangeTwoBatteriesKm: bike.rangeTwoBatteriesKm?.toString() ?? '',
    weightWithoutBatteryKg: bike.weightWithoutBatteryKg?.toString() ?? '',
    weightWithBatteryKg: bike.weightWithBatteryKg?.toString() ?? '',
    maxLoadKg: bike.maxLoadKg?.toString() ?? '',
    ingressProtection: bike.ingressProtection ?? '',
    standType: bike.standType ?? '',
    description: bike.description ?? '',
    countryOfOrigin: bike.countryOfOrigin ?? '',
    warrantyInfo: bike.warrantyInfo ?? '',
    serviceLife: bike.serviceLife ?? '',
    safetyRules: bike.safetyRules ?? '',
    weeklyPriceRub: (bike.weeklyPriceKop / 100).toString(),
    depositRub: (bike.depositKop / 100).toString(),
    status: bike.status,
  }
}

interface FieldProps {
  label: string
  value: string
  onChange: (value: string) => void
  type?: 'text' | 'number'
  min?: string
  step?: string
  placeholder?: string
  required?: boolean
}

function Field({
  label,
  value,
  onChange,
  type = 'text',
  min,
  step,
  placeholder,
  required,
}: FieldProps) {
  return (
    <label>
      {label}
      <input
        type={type}
        min={min}
        step={step}
        value={value}
        placeholder={placeholder}
        required={required}
        onChange={(event) => onChange(event.target.value)}
      />
    </label>
  )
}

interface TextareaFieldProps {
  label: string
  value: string
  onChange: (value: string) => void
  placeholder?: string
  rows?: number
}

function TextareaField({
  label,
  value,
  onChange,
  placeholder,
  rows = 4,
}: TextareaFieldProps) {
  return (
    <label className="field-wide">
      {label}
      <textarea
        rows={rows}
        value={value}
        placeholder={placeholder}
        onChange={(event) => onChange(event.target.value)}
      />
    </label>
  )
}

export function AdminPage() {
  const [form, setForm] = useState(emptyForm)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [files, setFiles] = useState<File[]>([])
  const [fileInputKey, setFileInputKey] = useState(0)
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )
  const queryClient = useQueryClient()
  const { isSuperAdmin } = useAuth()
  const { data: bikes, isLoading, isError, error } = useAdminBikes(isSuperAdmin)

  const editingBike = editingId ? bikes?.find((bike) => bike.id === editingId) : undefined

  const saveMutation = useMutation({
    mutationFn: async ({
      id,
      payload,
      photos,
    }: {
      id: string | null
      payload: CreateBikePayload
      photos: File[]
    }) => {
      const bike = id
        ? await bikesApi.update(id, payload)
        : await bikesApi.create(payload)

      const failedPhotos: string[] = []
      for (const photo of photos) {
        try {
          await bikesApi.uploadPhoto(bike.id, photo)
        } catch {
          failedPhotos.push(photo.name)
        }
      }

      return { failedPhotos }
    },
    onMutate: () => {
      setNotice(null)
    },
    onSuccess: ({ failedPhotos }) => {
      setForm(emptyForm)
      setEditingId(null)
      setFiles([])
      setFileInputKey((value) => value + 1)
      setNotice(
        failedPhotos.length > 0
          ? {
              tone: 'error',
              text: `Велосипед сохранён, но не удалось загрузить фото: ${failedPhotos.join(', ')}.`,
            }
          : { tone: 'success', text: 'Изменения сохранены.' },
      )
      void queryClient.invalidateQueries({ queryKey: ['bikes'] })
    },
  })

  const deletePhotoMutation = useMutation({
    mutationFn: ({ bikeId, photoId }: { bikeId: string; photoId: string }) =>
      bikesApi.deletePhoto(bikeId, photoId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['bikes'] })
    },
  })

  function updateField<K extends keyof BikeFormState>(
    field: K,
    value: BikeFormState[K],
  ) {
    setForm((current) => ({ ...current, [field]: value }))
  }

  function handleFiles(event: ChangeEvent<HTMLInputElement>) {
    setFiles(Array.from(event.target.files ?? []))
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()

    const payload: CreateBikePayload = {
      name: form.name,
      inventoryNo: form.inventoryNo,
      serialNo: form.serialNo || null,
      wheelSizeIn: toNumberOrNull(form.wheelSizeIn),
      brakes: form.brakes || null,
      drive: form.drive || null,
      maxSpeedKmh: toNumberOrNull(form.maxSpeedKmh),
      battery: form.battery || null,
      batteryCells: form.batteryCells || null,
      fullChargeHours: toNumberOrNull(form.fullChargeHours),
      rangeTwoBatteriesKm: toNumberOrNull(form.rangeTwoBatteriesKm),
      weightWithoutBatteryKg: toNumberOrNull(form.weightWithoutBatteryKg),
      weightWithBatteryKg: toNumberOrNull(form.weightWithBatteryKg),
      maxLoadKg: toNumberOrNull(form.maxLoadKg),
      ingressProtection: form.ingressProtection || null,
      standType: form.standType || null,
      description: form.description || null,
      countryOfOrigin: form.countryOfOrigin || null,
      warrantyInfo: form.warrantyInfo || null,
      serviceLife: form.serviceLife || null,
      safetyRules: form.safetyRules || null,
      weeklyPriceKop: Math.round(Number(form.weeklyPriceRub) * 100),
      depositKop: Math.round(Number(form.depositRub || '0') * 100),
      status: form.status,
    }

    saveMutation.mutate({ id: editingId, payload, photos: files })
  }

  function startEdit(bike: Bike) {
    setEditingId(bike.id)
    setForm(bikeToForm(bike))
    setFiles([])
    setFileInputKey((value) => value + 1)
    setNotice(null)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  function cancelEdit() {
    setEditingId(null)
    setForm(emptyForm)
    setFiles([])
    setFileInputKey((value) => value + 1)
    setNotice(null)
  }

  if (!isSuperAdmin) {
    return (
      <section className="admin-layout">
        <div>
          <p className="eyebrow">Администрирование</p>
          <h1>Аренда и документы</h1>
          <p className="muted">
            Оформляйте сделки аренды, проверяйте договоры и отправляйте их на подпись.
            Управление велосипедами и администраторами доступно главному администратору.
          </p>
        </div>
        <AdminRentalDealsSection />
        <AdminDocumentsSection />
      </section>
    )
  }

  return (
    <section className="admin-layout">
      <div>
        <p className="eyebrow">Администрирование</p>
        <h1>{editingId ? 'Редактировать велосипед' : 'Добавить электровелосипед'}</h1>
        <p className="muted">
          Заполните характеристики и загрузите фотографии. Цены указываются в рублях,
          в базе они хранятся в копейках.
        </p>
      </div>

      <form className="form panel" onSubmit={handleSubmit}>
        <fieldset className="form-section">
          <legend>Основное</legend>
          <div className="form-grid">
            <Field
              label="Название"
              value={form.name}
              onChange={(value) => updateField('name', value)}
              required
            />
            <Field
              label="Инвентарный номер"
              value={form.inventoryNo}
              onChange={(value) => updateField('inventoryNo', value)}
              required
            />
            <Field
              label="Серийный номер"
              value={form.serialNo}
              onChange={(value) => updateField('serialNo', value)}
            />
            <label>
              Статус
              <select
                value={form.status}
                onChange={(event) =>
                  updateField('status', event.target.value as BikeStatus)
                }
              >
                {Object.entries(statusLabels).map(([value, label]) => (
                  <option key={value} value={value}>
                    {label}
                  </option>
                ))}
              </select>
            </label>
          </div>
        </fieldset>

        <fieldset className="form-section">
          <legend>Характеристики</legend>
          <div className="form-grid">
            <Field
              label="Размер колёс, дюймы"
              type="number"
              step="0.1"
              min="0"
              value={form.wheelSizeIn}
              onChange={(value) => updateField('wheelSizeIn', value)}
            />
            <Field
              label="Тормоза"
              value={form.brakes}
              onChange={(value) => updateField('brakes', value)}
              placeholder="Дисковые гидравлические"
            />
            <Field
              label="Привод"
              value={form.drive}
              onChange={(value) => updateField('drive', value)}
              placeholder="Цепной"
            />
            <Field
              label="Макс. скорость, км/ч"
              type="number"
              min="0"
              value={form.maxSpeedKmh}
              onChange={(value) => updateField('maxSpeedKmh', value)}
            />
            <Field
              label="Батарея"
              value={form.battery}
              onChange={(value) => updateField('battery', value)}
              placeholder="48V 15Ah"
            />
            <Field
              label="Элементы батареи"
              value={form.batteryCells}
              onChange={(value) => updateField('batteryCells', value)}
            />
            <Field
              label="Полная зарядка, ч"
              type="number"
              step="0.1"
              min="0"
              value={form.fullChargeHours}
              onChange={(value) => updateField('fullChargeHours', value)}
            />
            <Field
              label="Пробег на 2 АКБ, км"
              type="number"
              min="0"
              value={form.rangeTwoBatteriesKm}
              onChange={(value) => updateField('rangeTwoBatteriesKm', value)}
            />
            <Field
              label="Вес без батареи, кг"
              type="number"
              step="0.1"
              min="0"
              value={form.weightWithoutBatteryKg}
              onChange={(value) => updateField('weightWithoutBatteryKg', value)}
            />
            <Field
              label="Вес с батареей, кг"
              type="number"
              step="0.1"
              min="0"
              value={form.weightWithBatteryKg}
              onChange={(value) => updateField('weightWithBatteryKg', value)}
            />
            <Field
              label="Макс. нагрузка, кг"
              type="number"
              min="0"
              value={form.maxLoadKg}
              onChange={(value) => updateField('maxLoadKg', value)}
            />
            <Field
              label="Защита от влаги и пыли"
              value={form.ingressProtection}
              onChange={(value) => updateField('ingressProtection', value)}
              placeholder="IP54"
            />
            <Field
              label="Тип подножки"
              value={form.standType}
              onChange={(value) => updateField('standType', value)}
            />
          </div>
        </fieldset>

        <fieldset className="form-section">
          <legend>Карточка товара для заявки на терминал</legend>
          <p className="muted">
            Эти сведения показываются на публичной странице велосипеда и нужны банку при
            подключении интернет-эквайринга: описание, свойства, гарантия и правила
            безопасного использования.
          </p>
          <div className="form-grid">
            <Field
              label="Страна-производитель"
              value={form.countryOfOrigin}
              onChange={(value) => updateField('countryOfOrigin', value)}
              placeholder="Китай"
            />
            <Field
              label="Гарантия"
              value={form.warrantyInfo}
              onChange={(value) => updateField('warrantyInfo', value)}
              placeholder="12 месяцев на раму и двигатель"
            />
            <Field
              label="Срок службы"
              value={form.serviceLife}
              onChange={(value) => updateField('serviceLife', value)}
              placeholder="5 лет"
            />
            <TextareaField
              label="Подробное описание и потребительские свойства"
              value={form.description}
              onChange={(value) => updateField('description', value)}
              placeholder="Что это за велосипед, для кого, какие свойства и комплектация"
            />
            <TextareaField
              label="Правила безопасного использования"
              value={form.safetyRules}
              onChange={(value) => updateField('safetyRules', value)}
              placeholder="Ограничения по весу, шлем, зарядка, эксплуатация в дождь и т. п."
            />
          </div>
        </fieldset>

        <fieldset className="form-section">
          <legend>Коммерческие условия</legend>
          <div className="form-grid">
            <Field
              label="Цена в неделю, ₽"
              type="number"
              step="0.01"
              min="0.01"
              value={form.weeklyPriceRub}
              onChange={(value) => updateField('weeklyPriceRub', value)}
              required
            />
            <Field
              label="Залог, ₽"
              type="number"
              step="0.01"
              min="0"
              value={form.depositRub}
              onChange={(value) => updateField('depositRub', value)}
            />
          </div>
        </fieldset>

        <fieldset className="form-section">
          <legend>Фотографии</legend>
          <label>
            Добавить фото
            <input
              key={fileInputKey}
              type="file"
              accept="image/jpeg,image/png,image/webp,image/gif,image/avif"
              multiple
              onChange={handleFiles}
            />
          </label>
          {files.length > 0 && (
            <p className="muted">Выбрано файлов: {files.length}</p>
          )}

          {editingBike && editingBike.photos.length > 0 && (
            <div className="photo-grid">
              {editingBike.photos.map((photo) => (
                <div key={photo.id} className="photo-card">
                  <img src={photo.url} alt={editingBike.name} />
                  <button
                    className="button button--ghost"
                    type="button"
                    disabled={deletePhotoMutation.isPending}
                    onClick={() =>
                      deletePhotoMutation.mutate({
                        bikeId: editingBike.id,
                        photoId: photo.id,
                      })
                    }
                  >
                    Удалить
                  </button>
                </div>
              ))}
            </div>
          )}
        </fieldset>

        <div className="actions">
          <button className="button" type="submit" disabled={saveMutation.isPending}>
            {saveMutation.isPending
              ? 'Сохранение…'
              : editingId
                ? 'Сохранить изменения'
                : 'Добавить велосипед'}
          </button>
          {editingId && (
            <button
              className="button button--ghost"
              type="button"
              onClick={cancelEdit}
            >
              Отменить редактирование
            </button>
          )}
        </div>

        {saveMutation.isError && (
          <p className="error">
            Не удалось сохранить:{' '}
            {saveMutation.error instanceof Error
              ? saveMutation.error.message
              : 'неизвестная ошибка'}
          </p>
        )}
        {notice && (
          <p className={notice.tone === 'success' ? 'success' : 'error'}>
            {notice.text}
          </p>
        )}
      </form>

      <section className="panel">
        <div className="page-heading">
          <h2>Велосипеды в системе</h2>
          {isLoading && <span className="muted">Загрузка…</span>}
        </div>

        {isError && (
          <p className="error">
            Не удалось загрузить список:{' '}
            {error instanceof Error ? error.message : 'неизвестная ошибка'}
          </p>
        )}

        {bikes?.length === 0 && <p className="muted">Пока нет велосипедов.</p>}

        <div className="admin-bike-list">
          {bikes?.map((bike) => (
            <article key={bike.id} className="admin-bike-row">
              {bike.photos[0] ? (
                <img src={bike.photos[0].url} alt={bike.name} />
              ) : (
                <div className="admin-bike-row__placeholder" />
              )}
              <div className="admin-bike-row__info">
                <strong>{bike.name}</strong>
                <span className="muted">
                  Инв. № {bike.inventoryNo} · {statusLabels[bike.status]} ·{' '}
                  {formatRubles(bike.weeklyPriceKop)} / нед.
                </span>
              </div>
              <button
                className="button button--ghost"
                type="button"
                onClick={() => startEdit(bike)}
              >
                Редактировать
              </button>
            </article>
          ))}
        </div>
      </section>

      <AdminRentalDealsSection />

      <AdminDocumentsSection />

      <AdminAdminsSection />
    </section>
  )
}
