export type DocumentKind =
  | 'rental_contract'
  | 'handover_act'
  | 'return_act'
  | 'additional_agreement'
  | 'parental_consent'

export type SignableDocumentStatus =
  | 'draft'
  | 'pending'
  | 'signed'
  | 'expired'
  | 'cancelled'

export interface AdminUser {
  id: string
  phone: string
  fullName: string
  email: string | null
}

export interface SignableDocument {
  id: string
  userId: string
  userFullName: string
  userPhone: string
  kind: DocumentKind
  kindLabel: string
  status: SignableDocumentStatus
  provider: string
  externalDocId: string | null
  createdAt: string
  signedAt: string | null
  hasSignature: boolean
}
