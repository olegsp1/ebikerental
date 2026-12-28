import { useState } from 'react'
import type { ChangeEvent, FormEvent } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { bikesApi } from '../../api/bikes'
import { rentalsApi } from '../../api/rentals'
import { formatRubles, statusLabels } from './bikeDisplay'
import { useAdminBikes } from './useBikes'
import { useBikeModels } from './useBikeModels'
import { useAuth } from '../auth/authContext'
import {
  dealStatusLabel,
  formatDateOnly,
  paymentStatusLabel,
} from '../rentals/rentalDisplay'
import type { Bike, BikeStatus, CreateBikePayload } from '../../types/bike'
import type { RentalDeal } from '../../types/rental'

interface BikeFormState {
  modelId: string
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
  charger: string
  chargerValueRub: string
  valueRub: string
  lossPenaltyRub: string
  description: string
  countryOfOrigin: string
  warrantyInfo: string
  serviceLife: string
  safetyRules: string
  dailyPriceRub: string
  dailyPriceWithoutDiscountRub: string
  depositRub: string
  status: BikeStatus
}

const emptyForm: BikeFormState = {
  modelId: '',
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
  charger: '',
  chargerValueRub: '',
  valueRub: '',
  lossPenaltyRub: '',
  description: '',
  countryOfOrigin: '',
  warrantyInfo: '',
  serviceLife: '',
  safetyRules: '',
  dailyPriceRub: '1500',
  dailyPriceWithoutDiscountRub: '',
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
    modelId: bike.modelId,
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
    charger: bike.charger ?? '',
    chargerValueRub: (bike.chargerValueKop / 100).toString(),
    valueRub: (bike.valueKop / 100).toString(),
    lossPenaltyRub: (bike.lossPenaltyKop / 100).toString(),
    description: bike.description ?? '',
    countryOfOrigin: bike.countryOfOrigin ?? '',
    warrantyInfo: bike.warrantyInfo ?? '',
    serviceLife: bike.serviceLife ?? '',
    safetyRules: bike.safetyRules ?? '',
    dailyPriceRub: (bike.dailyPriceKop / 100).toString(),
    dailyPriceWithoutDiscountRub:
      bike.dailyPriceWithoutDiscountKop != null
        ? (bike.dailyPriceWithoutDiscountKop / 100).toString()
        : '',
    depositRub: (bike.depositKop / 100).toString(),
    status: bike.status,
  }
}

function customerLabel(deal: RentalDeal): string {
  const name = deal.userFullName?.trim()
  return name ? `${name} (${deal.userPhone})` : deal.userPhone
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

export function AdminBikesSection() {
  const [formOpen, setFormOpen] = useState(false)
  const [form, setForm] = useState(emptyForm)
  const [editingId, setEditingId] = useState<string | null>(null)
  const [templateBikeId, setTemplateBikeId] = useState('')
  const [files, setFiles] = useState<File[]>([])
  const [fileInputKey, setFileInputKey] = useState(0)
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )
  const queryClient = useQueryClient()
  const { isSuperAdmin } = useAuth()
  const { data: bikes, isLoading, isError, error } = useAdminBikes(true)
  const { data: bikeModels } = useBikeModels(true)
  const dealsQuery = useQuery({
    queryKey: ['admin-rental-deals'],
    queryFn: rentalsApi.list,
  })

  const editingBike = editingId ? bikes?.find((bike) => bike.id === editingId) : undefined
  const deals = dealsQuery.data ?? []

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
      closeForm()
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

  const statusMutation = useMutation({
    mutationFn: ({ id, status }: { id: string; status: BikeStatus }) =>
      bikesApi.updateStatus(id, status),
    onMutate: () => {
      setNotice(null)
    },
    onSuccess: (bike) => {
      setNotice({
        tone: 'success',
        text: `Статус велосипеда «${bike.name}»: ${statusLabels[bike.status]}.`,
      })
      void queryClient.invalidateQueries({ queryKey: ['bikes'] })
    },
    onError: (mutationError) => {
      setNotice({
        tone: 'error',
        text: `Не удалось изменить статус: ${
          mutationError instanceof Error ? mutationError.message : 'неизвестная ошибка'
        }`,
      })
    },
  })

  const deleteMutation = useMutation({
    mutationFn: (id: string) => bikesApi.remove(id),
    onMutate: () => {
      setNotice(null)
    },
    onSuccess: (_data, id) => {
      if (editingId === id) {
        closeForm()
      }
      setNotice({ tone: 'success', text: 'Велосипед удалён.' })
      void queryClient.invalidateQueries({ queryKey: ['bikes'] })
    },
    onError: (mutationError) => {
      setNotice({
        tone: 'error',
        text: `Не удалось удалить велосипед: ${
          mutationError instanceof Error ? mutationError.message : 'неизвестная ошибка'
        }`,
      })
    },
  })

  const deletePhotoMutation = useMutation({
    mutationFn: ({ bikeId, photoId }: { bikeId: string; photoId: string }) =>
      bikesApi.deletePhoto(bikeId, photoId),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['bikes'] })
    },
  })

  function closeForm() {
    setEditingId(null)
    setTemplateBikeId('')
    setForm(emptyForm)
    setFiles([])
    setFileInputKey((value) => value + 1)
    setFormOpen(false)
  }

  function applyTemplate(id: string) {
    setTemplateBikeId(id)
    const template = bikes?.find((bike) => bike.id === id)
    if (!template) {
      return
    }

    setForm(bikeToForm(template))
    setNotice(null)
  }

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
      modelId: form.modelId,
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
      charger: form.charger || null,
      chargerValueKop: Math.round(Number(form.chargerValueRub || '0') * 100),
      valueKop: Math.round(Number(form.valueRub || '0') * 100),
      lossPenaltyKop: Math.round(Number(form.lossPenaltyRub || '0') * 100),
      description: form.description || null,
      countryOfOrigin: form.countryOfOrigin || null,
      warrantyInfo: form.warrantyInfo || null,
      serviceLife: form.serviceLife || null,
      safetyRules: form.safetyRules || null,
      dailyPriceKop: Math.round(Number(form.dailyPriceRub) * 100),
      dailyPriceWithoutDiscountKop: form.dailyPriceWithoutDiscountRub.trim()
        ? Math.round(Number(form.dailyPriceWithoutDiscountRub) * 100)
        : null,
      depositKop: Math.round(Number(form.depositRub || '0') * 100),
      status: form.status,
    }

    saveMutation.mutate({ id: editingId, payload, photos: files })
  }

  function startCreate() {
    setEditingId(null)
    setTemplateBikeId('')
    setForm(emptyForm)
    setFiles([])
    setFileInputKey((value) => value + 1)
    setNotice(null)
    setFormOpen(true)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  function startEdit(bike: Bike) {
    setEditingId(bike.id)
    setTemplateBikeId('')
    setForm(bikeToForm(bike))
    setFiles([])
    setFileInputKey((value) => value + 1)
    setNotice(null)
    setFormOpen(true)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  function handleDelete(bike: Bike) {
    if (
      !window.confirm(
        `Удалить велосипед «${bike.name}»? Это действие нельзя отменить.`,
      )
    ) {
      return
    }

    deleteMutation.mutate(bike.id)
  }

  return (
    <>
      {!isSuperAdmin && (
        <p className="muted">
          Просмотр доступен всем администраторам; изменять данные, статус и удалять
          велосипеды может только главный администратор.
        </p>
      )}

      {notice && (
        <p className={notice.tone === 'success' ? 'success' : 'error'}>{notice.text}</p>
      )}

      {isSuperAdmin && formOpen && (
        <form className="form panel" onSubmit={handleSubmit}>
          <div>
            <p className="eyebrow">{editingId ? 'Редактирование' : 'Новый велосипед'}</p>
            <h2>
              {editingId
                ? `Редактировать: ${editingBike?.name ?? 'велосипед'}`
                : 'Добавить электровелосипед'}
            </h2>
            <p className="muted">
              Заполните характеристики и загрузите фотографии. Цены указываются в рублях,
              в базе они хранятся в копейках. Велосипед добавляется в выбранную папку
              модели; сами папки создаются в разделе «Папки моделей».
            </p>
          </div>

          {!editingId && (
            <fieldset className="form-section">
              <legend>Шаблон</legend>
              <p className="muted">
                Выберите существующий велосипед — все поля формы будут заполнены по
                его подобию: папка модели, название, характеристики, карточка товара,
                цены, залог и статус. Перед сохранением проверьте и при необходимости
                измените инвентарный и серийный номера.
              </p>
              <div className="form-grid">
                <label>
                  Велосипед-шаблон
                  <select
                    value={templateBikeId}
                    onChange={(event) => applyTemplate(event.target.value)}
                  >
                    <option value="">Не использовать шаблон</option>
                    {[...(bikes ?? [])]
                      .sort((a, b) => a.name.localeCompare(b.name, 'ru'))
                      .map((bike) => (
                        <option key={bike.id} value={bike.id}>
                          {bike.name} · инв. № {bike.inventoryNo}
                        </option>
                      ))}
                  </select>
                </label>
              </div>
            </fieldset>
          )}

          <fieldset className="form-section">
            <legend>Основное</legend>
            <div className="form-grid">
              <label>
                Папка модели
                <select
                  value={form.modelId}
                  required
                  onChange={(event) => updateField('modelId', event.target.value)}
                >
                  <option value="" disabled>
                    Выберите папку
                  </option>
                  {bikeModels?.map((model) => (
                    <option key={model.id} value={model.id}>
                      {model.name}
                    </option>
                  ))}
                </select>
              </label>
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
              <Field
                label="Зарядное устройство"
                value={form.charger}
                onChange={(value) => updateField('charger', value)}
                placeholder="Elvira 54.6V 2A"
              />
              <Field
                label="Стоимость зарядного устройства, ₽"
                type="number"
                step="0.01"
                min="0"
                value={form.chargerValueRub}
                onChange={(value) => updateField('chargerValueRub', value)}
              />
              <Field
                label="Оценочная стоимость, ₽"
                type="number"
                step="0.01"
                min="0"
                value={form.valueRub}
                onChange={(value) => updateField('valueRub', value)}
              />
              <Field
                label="Штраф при потере велосипеда, ₽"
                type="number"
                step="0.01"
                min="0"
                value={form.lossPenaltyRub}
                onChange={(value) => updateField('lossPenaltyRub', value)}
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
                label="Цена в день, ₽"
                type="number"
                step="0.01"
                min="0.01"
                value={form.dailyPriceRub}
                onChange={(value) => updateField('dailyPriceRub', value)}
                required
              />
              <Field
                label="Цена без скидки, ₽"
                type="number"
                step="0.01"
                min="0.01"
                value={form.dailyPriceWithoutDiscountRub}
                onChange={(value) => updateField('dailyPriceWithoutDiscountRub', value)}
                placeholder="Пусто — без скидки"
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
            <button
              className="button button--ghost"
              type="button"
              onClick={closeForm}
            >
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
            <h2>Велосипеды в системе</h2>
            {!isSuperAdmin && <span className="muted">Только просмотр</span>}
          </div>
          {isSuperAdmin && !formOpen && (
            <button className="button" type="button" onClick={startCreate}>
              Добавить велосипед
            </button>
          )}
        </div>

        {isLoading && <p className="muted">Загрузка…</p>}
        {isError && (
          <p className="error">
            Не удалось загрузить список:{' '}
            {error instanceof Error ? error.message : 'неизвестная ошибка'}
          </p>
        )}
        {dealsQuery.isError && (
          <p className="error">
            Не удалось загрузить данные об аренде:{' '}
            {dealsQuery.error instanceof Error
              ? dealsQuery.error.message
              : 'неизвестная ошибка'}
          </p>
        )}

        {!isLoading && !isError && bikes?.length === 0 && (
          <p className="muted">Пока нет велосипедов.</p>
        )}

        <div className="admin-bike-list">
          {bikes?.map((bike) => {
            const bikeDeals = deals.filter((deal) => deal.bikeId === bike.id)
            const activeDeal = bikeDeals.find((deal) => deal.status === 'active')

            return (
              <article key={bike.id} className="admin-bike-row admin-bike-row--manage">
                {bike.photos[0] ? (
                  <img src={bike.photos[0].url} alt={bike.name} />
                ) : (
                  <div className="admin-bike-row__placeholder" />
                )}
                <div className="admin-bike-row__info">
                  <strong>{bike.name}</strong>
                  <span className="muted">Папка модели: {bike.modelName}</span>
                  <span className="muted">
                    Инв. № {bike.inventoryNo} · {formatRubles(bike.dailyPriceKop)} / день
                    {bike.dailyPriceWithoutDiscountKop != null && (
                      <>
                        {' '}
                        <s className="price-old">
                          {formatRubles(bike.dailyPriceWithoutDiscountKop)}
                        </s>
                      </>
                    )}
                    {' · '}Залог {formatRubles(bike.depositKop)}
                  </span>
                  <span className="admin-bike-row__rental">
                    {dealsQuery.isLoading ? (
                      'Загрузка данных об аренде…'
                    ) : activeDeal ? (
                      <>
                        Арендует: <strong>{customerLabel(activeDeal)}</strong> ·{' '}
                        {formatDateOnly(activeDeal.rentalPeriodStart)} —{' '}
                        {formatDateOnly(activeDeal.rentalPeriodEnd)} ·{' '}
                        {dealStatusLabel(activeDeal.status)} ·{' '}
                        {paymentStatusLabel(activeDeal.paymentStatus)}
                      </>
                    ) : (
                      'Сейчас не арендован'
                    )}
                  </span>
                  {bikeDeals.length > 0 && (
                    <details className="admin-bike-row__history">
                      <summary>История аренд ({bikeDeals.length})</summary>
                      <ul>
                        {bikeDeals.map((deal) => (
                          <li key={deal.id}>
                            {customerLabel(deal)} ·{' '}
                            {formatDateOnly(deal.rentalPeriodStart)} —{' '}
                            {formatDateOnly(deal.rentalPeriodEnd)} ·{' '}
                            {dealStatusLabel(deal.status)} ·{' '}
                            {paymentStatusLabel(deal.paymentStatus)}
                          </li>
                        ))}
                      </ul>
                    </details>
                  )}
                </div>
                <div className="admin-bike-row__actions">
                  {isSuperAdmin ? (
                    <>
                      <label className="admin-bike-status">
                        Статус
                        <select
                          value={bike.status}
                          disabled={statusMutation.isPending}
                          onChange={(event) =>
                            statusMutation.mutate({
                              id: bike.id,
                              status: event.target.value as BikeStatus,
                            })
                          }
                        >
                          {Object.entries(statusLabels).map(([value, label]) => (
                            <option key={value} value={value}>
                              {label}
                            </option>
                          ))}
                        </select>
                      </label>
                      <button
                        className="button button--ghost"
                        type="button"
                        onClick={() => startEdit(bike)}
                      >
                        Редактировать
                      </button>
                      <button
                        className="button button--danger"
                        type="button"
                        disabled={deleteMutation.isPending}
                        onClick={() => handleDelete(bike)}
                      >
                        Удалить
                      </button>
                    </>
                  ) : (
                    <span className={`badge badge--${bike.status}`}>
                      {statusLabels[bike.status]}
                    </span>
                  )}
                </div>
              </article>
            )
          })}
        </div>
      </section>
    </>
  )
}
