interface BrandMarkProps {
  className?: string
}

/**
 * The Sombrero Motors wordmark: a Yellowtail script name with the italic red
 * "Motors" sub-brand tucked under the right side, as in the brand reference.
 */
export function BrandMark({ className }: BrandMarkProps) {
  return (
    <span
      className={className ? `brand-mark ${className}` : 'brand-mark'}
      aria-label="Sombrero Motors"
    >
      <span className="brand-mark__script" aria-hidden="true">
        Sombrero
      </span>
      <span className="brand-mark__sub" aria-hidden="true">
        Motors
      </span>
    </span>
  )
}
