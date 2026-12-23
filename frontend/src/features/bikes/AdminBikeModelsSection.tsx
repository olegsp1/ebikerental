import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { bikeModelsApi } from '../../api/bikeModels'
import { useAuth } from '../auth/authContext'
import { useBikeModels } from './useBikeModels'
import type { BikeModel } from '../../types/bikeModel'

export function AdminBikeModelsSection() {
  const queryClient = useQueryClient()
  const { isSuperAdmin } = useAuth()
  const { data: models, isLoading, isError, error } = useBikeModels(true)
  const [formOpen, setFormOpen] = useState(false)
  const [name, setName] = useState('')
  const [editingId, setEditingId] = useState<string | null>(null)
  const [notice, setNotice] = useState<{ tone: 'success' | 'error'; text: string } | null>(
    null,
  )

  const editingModel = editingId
    ? models?.find((model) => model.id === editingId)
    : undefined

  const saveMutation = useMutation({
    mutationFn: ({ id, modelName }: { id: string | null; modelName: string }) =>
      id
        ? bikeModelsApi.update(id, { name: modelName })
        : bikeModelsApi.create({ name: modelName }),
    onMutate: () => setNotice(null),
    onSuccess: () => {
      closeForm()
      setNotice({ tone: 'success', text: 'Папка модели сохранена.' })
      void queryClient.invalidateQueries({ queryKey: ['bike-models'] })
      void queryClient.invalidateQueries({ queryKey: ['bikes'] })
    },
  })

  const deleteMutation = useMutation({
    mutationFn: (id: string) => bikeModelsApi.remove(id),
    onMutate: () => setNotice(null),
    onSuccess: (_data, id) => {
      if (editingId === id) {
        closeForm()
      }
      setNotice({ tone: 'success', text: 'Папка модели удалена.' })
      void queryClient.invalidateQueries({ queryKey: ['bike-models'] })
    },
    onError: (mutationError) => {
      setNotice({
        tone: 'error',
        text: `Не удалось удалить папку: ${
          mutationError instanceof Error ? mutationError.message : 'неизвестная ошибка'
        }`,
      })
    },
  })

  function closeForm() {
    setEditingId(null)
    setName('')
    setFormOpen(false)
  }

  function startCreate() {
    setEditingId(null)
    setName('')
    setNotice(null)
    setFormOpen(true)
  }

  function startEdit(model: BikeModel) {
    setEditingId(model.id)
    setName(model.name)
    setNotice(null)
    setFormOpen(true)
    window.scrollTo({ top: 0, behavior: 'smooth' })
  }

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    saveMutation.mutate({ id: editingId, modelName: name.trim() })
  }

  function handleDelete(model: BikeModel) {
    if (
      !window.confirm(
        `Удалить папку модели «${model.name}»? Папку с велосипедами удалить нельзя.`,
      )
    ) {
      return
    }

    deleteMutation.mutate(model.id)
  }

  return (
    <>
      {!isSuperAdmin && (
        <p className="muted">
          Просмотр папок доступен всем администраторам; создавать, переименовывать и
          удалять папки может только главный администратор.
        </p>
      )}

      {notice && (
        <p className={notice.tone === 'success' ? 'success' : 'error'}>{notice.text}</p>
      )}

      {isSuperAdmin && formOpen && (
        <form className="form panel" onSubmit={handleSubmit}>
          <div>
            <p className="eyebrow">
              {editingId ? 'Редактирование' : 'Новая папка'}
            </p>
            <h2>
              {editingId
                ? `Редактировать: ${editingModel?.name ?? 'папка'}`
                : 'Создать папку модели'}
            </h2>
            <p className="muted">
              Папки создаются отдельно от велосипедов и показываются в каталоге на
              главной странице. Названия могут совпадать — это будут разные папки.
            </p>
          </div>

          <label>
            Название папки
            <input
              value={name}
              required
              maxLength={100}
              placeholder="Elvira City 26"
              onChange={(event) => setName(event.target.value)}
            />
          </label>

          <div className="actions">
            <button className="button" type="submit" disabled={saveMutation.isPending}>
              {saveMutation.isPending
                ? 'Сохранение…'
                : editingId
                  ? 'Сохранить изменения'
                  : 'Создать папку'}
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
            <h2>Папки моделей</h2>
            {!isSuperAdmin && <span className="muted">Только просмотр</span>}
          </div>
          {isSuperAdmin && !formOpen && (
            <button className="button" type="button" onClick={startCreate}>
              Создать папку
            </button>
          )}
        </div>

        {isLoading && <p className="muted">Загрузка…</p>}
        {isError && (
          <p className="error">
            Не удалось загрузить папки:{' '}
            {error instanceof Error ? error.message : 'неизвестная ошибка'}
          </p>
        )}
        {!isLoading && !isError && models?.length === 0 && (
          <p className="muted">Пока нет папок моделей.</p>
        )}

        <div className="battery-list">
          {models?.map((model) => (
            <article key={model.id} className="battery-row">
              <div className="battery-row__info">
                <strong>{model.name}</strong>
              </div>

              {isSuperAdmin && (
                <div className="battery-row__actions">
                  <button
                    className="button button--ghost"
                    type="button"
                    onClick={() => startEdit(model)}
                  >
                    Переименовать
                  </button>
                  <button
                    className="button button--danger"
                    type="button"
                    disabled={deleteMutation.isPending}
                    onClick={() => handleDelete(model)}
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
