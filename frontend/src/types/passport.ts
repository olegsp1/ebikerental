export interface PassportData {
  series: string
  number: string
  issuedBy: string
  issueDate: string
  departmentCode: string
}

export interface UserPassportProfile {
  userId: string
  phone: string
  fullName: string
  email: string | null
  hasPassportData: boolean
  passport: PassportData | null
}

export type SavePassportDataPayload = PassportData
