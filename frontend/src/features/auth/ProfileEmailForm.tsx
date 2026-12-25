import { useState } from 'react'
import type { FormEvent } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { authApi } from '../../api/auth'
import type { AuthMe } from '../../types/auth'

interface ProfileEmailFormProps {
  currentEmail: string | null
}

export function ProfileEmailForm({ currentEmail }: ProfileEmailFormProps) {
  const queryClient = useQueryClient()
  const [email, setEmail] = useState(currentEmail ?? '')
  const [notice, setNotice] = useState<{
    tone: 'success' | 'error'
    text: string
  } | null>(null)

  const mutation = useMutation({
    mutationFn: (nextEmail: string) => authApi.updateEmail(nextEmail),
    onMutate: () => {
      setNotice(null)
    },
    onSuccess: (updated) => {
      queryClient.setQueryData<AuthMe>(['auth', 'me'], updated)
      setEmail(updated.email ?? '')
      setNotice({ tone: 'success', text: 'Email сохранён.' })
    },
  })

  function handleSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    mutation.mutate(email.trim())
  }

  return (
    <form className="profile-email-form" onSubmit={handleSubmit}>
      <label>
        <span>Email для чеков и уведомлений</span>
        <input
          type="email"
          name="email"
          autoComplete="email"
          required
          maxLength={255}
          value={email}
          placeholder="name@example.com"
          onChange={(event) => setEmail(event.target.value)}
        />
      </label>
      <button
        className="button button--ghost"
        type="submit"
        disabled={mutation.isPending}
      >
        {mutation.isPending ? 'Сохранение…' : 'Сохранить email'}
      </button>
      {mutation.error && (
        <p className="error">
          {mutation.error instanceof Error
            ? mutation.error.message
            : 'Не удалось сохранить email'}
        </p>
      )}
      {notice && <p className="success">{notice.text}</p>}
    </form>
  )
}
