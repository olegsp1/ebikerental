export interface BatteryLabelParts {
  brand: string
  name?: string
  model?: string
  number?: string
  type?: string
}

export function formatBatteryLabel(battery: BatteryLabelParts): string {
  const name = battery.name ?? battery.model ?? ''
  const parts = [`${battery.brand} ${name}`.trim()]
  const number = battery.number?.trim()
  const type = battery.type?.trim()

  if (number) {
    parts.push(`№ ${number}`)
  }
  if (type) {
    parts.push(`тип: ${type}`)
  }

  return parts.filter(Boolean).join(' · ')
}
