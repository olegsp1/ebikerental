import { api } from './client'
import type {
  AuthMe,
  AuthSession,
  PhoneCodeResponse,
  PhoneVerificationResponse,
  RegisterPhonePayload,
} from '../types/auth'

export const authApi = {
  requestPhoneCode: (phone: string) =>
    api.post<PhoneCodeResponse>('/auth/phone/request-code', { phone }),
  verifyPhoneCode: (phone: string, code: string) =>
    api.post<PhoneVerificationResponse>('/auth/phone/verify', { phone, code }),
  registerPhone: (payload: RegisterPhonePayload) =>
    api.post<AuthSession>('/auth/phone/register', payload),
  adminLogin: (login: string, password: string) =>
    api.post<AuthSession>('/auth/admin/login', { login, password }),
  me: () => api.get<AuthMe>('/auth/me'),
}
