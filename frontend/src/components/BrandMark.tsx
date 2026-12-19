interface BrandMarkProps {
  className?: string
}

/**
 * The Legendary Electrosport wordmark: a SignPainter HouseScript name with the italic
 * red "Electrosport" sub-brand tucked under the right side, as in the brand
 * reference.
 */
export function BrandMark({ className }: BrandMarkProps) {
  return (
    <span
      className={className ? `brand-mark ${className}` : 'brand-mark'}
      aria-label="Legendary Electrosport"
    >
      <span className="brand-mark__script" aria-hidden="true">
        Legendary
      </span>
      <span className="brand-mark__sub" aria-hidden="true">
        Electrosport
      </span>
    </span>
  )
}
