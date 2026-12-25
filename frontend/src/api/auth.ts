import { api } from './client'
import type {
  AuthMe,
  AuthSession,
  PhoneCallStartResponse,
  PhoneCallStatusResponse,
  RegisterPhonePayload,
} from '../types/auth'

export const authApi = {
  startPhoneCall: (phone: string) =>
    api.post<PhoneCallStartResponse>('/auth/phone/call', { phone }),
  getPhoneCallStatus: (verificationId: string) =>
    api.get<PhoneCallStatusResponse>(
      `/auth/phone/call/${encodeURIComponent(verificationId)}`,
    ),
  registerPhone: (payload: RegisterPhonePayload) =>
    api.post<AuthSession>('/auth/phone/register', payload),
  adminLogin: (login: string, password: string) =>
    api.post<AuthSession>('/auth/admin/login', { login, password }),
  me: () => api.get<AuthMe>('/auth/me'),
  updateEmail: (email: string) =>
    api.put<AuthMe>('/auth/me/email', { email }),
}
