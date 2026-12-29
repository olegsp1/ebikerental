import { api } from './client'
import type {
  AdminUser,
  DocumentKind,
  SignableDocument,
} from '../types/document'

export interface CreateDocumentPayload {
  userId: string
  kind: DocumentKind
  file: File
}

export const documentsApi = {
  searchUsers: (search: string) => {
    const query = search.trim()
    return api.get<AdminUser[]>(
      `/admin/users${query ? `?search=${encodeURIComponent(query)}` : ''}`,
    )
  },
  list: () => api.get<SignableDocument[]>('/admin/documents'),
  listHidden: () => api.get<SignableDocument[]>('/admin/documents/hidden'),
  myList: () => api.get<SignableDocument[]>('/account/documents'),
  downloadMySignedFile: (id: string) =>
    api.getBlob(`/account/documents/${id}/file`),
  create: ({ userId, kind, file }: CreateDocumentPayload) => {
    const form = new FormData()
    form.append('userId', userId)
    form.append('kind', kind)
    form.append('file', file)
    return api.postForm<SignableDocument>('/admin/documents', form)
  },
  refresh: (id: string) =>
    api.post<SignableDocument>(`/admin/documents/${id}/refresh`, {}),
  downloadFile: (id: string, signed: boolean) =>
    api.getBlob(
      `/admin/documents/${id}/file${signed ? '?signed=true' : ''}`,
    ),
}
