import {
  AUTH_UNAUTHORIZED_EVENT,
  clearStoredAuthSession,
  getStoredAccessToken,
} from './authStorage'

const API_BASE_URL = import.meta.env.VITE_API_URL ?? '/api'

export class ApiError extends Error {
  public readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
    this.name = 'ApiError'
  }
}

function parseErrorMessage(body: string, status: number): string {
  if (!body) {
    return `Request failed with status ${status}`
  }

  try {
    const parsed: unknown = JSON.parse(body)
    if (typeof parsed === 'object' && parsed !== null) {
      const problem = parsed as {
        message?: unknown
        detail?: unknown
        title?: unknown
        errors?: Record<string, unknown>
      }

      if (typeof problem.message === 'string' && problem.message) {
        return problem.message
      }

      // ASP.NET Core ProblemDetails puts the human-readable reason in `detail`,
      // while `title` is just the generic HTTP status name ("Bad Gateway").
      if (typeof problem.detail === 'string' && problem.detail) {
        return problem.detail
      }

      if (problem.errors && typeof problem.errors === 'object') {
        const messages = Object.values(problem.errors)
          .flatMap((value) => (Array.isArray(value) ? value : [value]))
          .filter((value): value is string => typeof value === 'string')

        if (messages.length > 0) {
          return messages.join(' ')
        }
      }

      if (typeof problem.title === 'string' && problem.title) {
        return problem.title
      }
    }
  } catch {
    // Not JSON: return the raw response text below.
  }

  return body
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const token = getStoredAccessToken()
  const isFormData = init?.body instanceof FormData
  const response = await fetch(`${API_BASE_URL}${path}`, {
    ...init,
    headers: {
      Accept: 'application/json',
      ...(init?.body && !isFormData ? { 'Content-Type': 'application/json' } : {}),
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
      ...init?.headers,
    },
  })

  if (!response.ok) {
    const body = await response.text()
    if (response.status === 401 && token) {
      clearStoredAuthSession()
      window.dispatchEvent(new Event(AUTH_UNAUTHORIZED_EVENT))
    }

    throw new ApiError(response.status, parseErrorMessage(body, response.status))
  }

  if (response.status === 204) {
    return undefined as T
  }

  return response.json() as Promise<T>
}

async function requestBlob(path: string): Promise<Blob> {
  const token = getStoredAccessToken()
  const response = await fetch(`${API_BASE_URL}${path}`, {
    headers: {
      ...(token ? { Authorization: `Bearer ${token}` } : {}),
    },
  })

  if (!response.ok) {
    const body = await response.text()
    if (response.status === 401 && token) {
      clearStoredAuthSession()
      window.dispatchEvent(new Event(AUTH_UNAUTHORIZED_EVENT))
    }

    throw new ApiError(response.status, parseErrorMessage(body, response.status))
  }

  return response.blob()
}

export const api = {
  get: <T>(path: string) => request<T>(path),
  getBlob: (path: string) => requestBlob(path),
  post: <T>(path: string, body: unknown) =>
    request<T>(path, { method: 'POST', body: JSON.stringify(body) }),
  postForm: <T>(path: string, body: FormData) =>
    request<T>(path, { method: 'POST', body }),
  put: <T>(path: string, body: unknown) =>
    request<T>(path, { method: 'PUT', body: JSON.stringify(body) }),
  patch: <T>(path: string, body: unknown) =>
    request<T>(path, { method: 'PATCH', body: JSON.stringify(body) }),
  putForm: <T>(path: string, body: FormData) =>
    request<T>(path, { method: 'PUT', body }),
  delete: <T>(path: string) => request<T>(path, { method: 'DELETE' }),
}
