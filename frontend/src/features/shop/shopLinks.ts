export function toHref(value: string) {
  return /^https?:\/\//i.test(value) ? value : `https://${value}`
}
