function Wheel({ cx, cy }: { cx: number; cy: number }) {
  const spokes = Array.from({ length: 16 }, (_, index) => index * 22.5)

  return (
    <g>
      <circle cx={cx} cy={cy} r={118} fill="none" stroke="#000000" strokeWidth={24} />
      <circle
        cx={cx}
        cy={cy}
        r={131}
        fill="none"
        stroke="#85858F"
        strokeWidth={2}
        opacity={0.55}
      />
      <circle
        cx={cx}
        cy={cy}
        r={105}
        fill="none"
        stroke="#85858F"
        strokeWidth={2}
        opacity={0.55}
      />
      <circle
        cx={cx}
        cy={cy}
        r={97}
        fill="none"
        stroke="#343442"
        strokeWidth={13}
      />
      <circle
        cx={cx}
        cy={cy}
        r={89}
        fill="none"
        stroke="#E8E8E8"
        strokeWidth={2}
        opacity={0.5}
      />
      {spokes.map((angle) => (
        <line
          key={angle}
          x1={cx}
          y1={cy - 88}
          x2={cx}
          y2={cy}
          stroke="#85858F"
          strokeWidth={2}
          opacity={0.65}
          transform={`rotate(${angle} ${cx} ${cy})`}
        />
      ))}
      <circle cx={cx} cy={cy} r={17} fill="#343442" stroke="#E8E8E8" strokeWidth={3} />
      <circle cx={cx} cy={cy} r={6} fill="#A00000" />
    </g>
  )
}

/**
 * Hand-drawn vector e-bike for the home hero. Keeps the hero independent of
 * uploaded catalog photos while matching the black / slate / red palette.
 */
export function HeroBikeArt() {
  return (
    <svg
      className="hero-bike"
      viewBox="0 0 680 500"
      role="presentation"
      aria-hidden="true"
    >
      <defs>
        <radialGradient id="hero-glow" cx="50%" cy="50%" r="50%">
          <stop offset="0%" stopColor="#A00000" stopOpacity="0.58" />
          <stop offset="55%" stopColor="#A00000" stopOpacity="0.2" />
          <stop offset="100%" stopColor="#A00000" stopOpacity="0" />
        </radialGradient>
        <linearGradient id="hero-frame" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#A00000" />
          <stop offset="100%" stopColor="#000000" />
        </linearGradient>
        <linearGradient id="hero-metal" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#E8E8E8" />
          <stop offset="100%" stopColor="#85858F" />
        </linearGradient>
        <linearGradient id="hero-beam" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0%" stopColor="#E8E8E8" stopOpacity="0.5" />
          <stop offset="100%" stopColor="#E8E8E8" stopOpacity="0" />
        </linearGradient>
        <linearGradient id="hero-fade" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#000000" stopOpacity="0" />
          <stop offset="100%" stopColor="#000000" stopOpacity="0.7" />
        </linearGradient>
        <filter id="hero-soft" x="-60%" y="-60%" width="220%" height="220%">
          <feGaussianBlur stdDeviation="12" />
        </filter>
        <filter id="hero-bloom" x="-80%" y="-80%" width="260%" height="260%">
          <feGaussianBlur stdDeviation="4" result="blur" />
          <feMerge>
            <feMergeNode in="blur" />
            <feMergeNode in="SourceGraphic" />
          </feMerge>
        </filter>
      </defs>

      <circle cx="350" cy="265" r="286" fill="url(#hero-glow)" />

      <g opacity="0.35" stroke="#85858F" strokeWidth="1">
        <line x1="30" y1="136" x2="185" y2="136" />
        <line x1="570" y1="92" x2="655" y2="92" />
        <line x1="598" y1="424" x2="668" y2="424" />
        <line x1="18" y1="396" x2="96" y2="396" />
      </g>

      <path
        d="M478 205 L660 152 L660 252 L478 218 Z"
        fill="url(#hero-beam)"
        opacity="0.4"
      />

      <ellipse cx="345" cy="465" rx="292" ry="18" fill="#000000" opacity="0.72" />
      <ellipse
        cx="345"
        cy="461"
        rx="250"
        ry="7"
        fill="#A00000"
        opacity="0.35"
        filter="url(#hero-soft)"
      />

      <Wheel cx={180} cy={330} />
      <Wheel cx={510} cy={330} />

      <g fill="none" strokeLinecap="round" strokeLinejoin="round">
        <path
          d="M180 330 L330 325 L280 170 Z M280 170 L448 180 L330 325 M448 196 L510 330"
          stroke="#000000"
          strokeWidth={22}
        />
        <path
          d="M180 330 L330 325 L280 170 Z M280 170 L448 180 L330 325"
          stroke="url(#hero-frame)"
          strokeWidth={14}
        />
        <path
          d="M448 196 L510 330"
          stroke="url(#hero-metal)"
          strokeWidth={13}
        />
        <path
          d="M448 180 L460 132 L528 112"
          stroke="#000000"
          strokeWidth={13}
        />
        <path
          d="M448 180 L460 132 L528 112"
          stroke="#85858F"
          strokeWidth={7}
        />
        <path d="M518 114 L552 109" stroke="#000000" strokeWidth={11} />
        <path d="M448 180 L444 158" stroke="#E8E8E8" strokeWidth={3} opacity={0.6} />
        <path d="M280 170 L260 121" stroke="#000000" strokeWidth={13} />
        <path d="M280 170 L260 121" stroke="#85858F" strokeWidth={7} />
        <path
          d="M222 127 Q258 109 300 122 Q314 127 300 136 L227 136 Q212 134 222 127 Z"
          fill="#000000"
          stroke="#E8E8E8"
          strokeWidth={2.5}
        />
        <path
          d="M180 330 L330 325"
          stroke="#85858F"
          strokeWidth={3}
          strokeDasharray="5 6"
          opacity={0.8}
        />
      </g>

      <g transform="translate(352 258) rotate(-47.5)">
        <rect
          x="0"
          y="-27"
          width="132"
          height="54"
          rx="9"
          fill="#343442"
          stroke="#E8E8E8"
          strokeWidth={2.5}
        />
        <rect x="13" y="-17" width="15" height="34" rx="2" fill="#A00000" />
        <rect x="34" y="-17" width="15" height="34" rx="2" fill="#A00000" />
        <rect x="55" y="-17" width="15" height="34" rx="2" fill="#A00000" />
        <rect x="76" y="-17" width="15" height="34" rx="2" fill="#A00000" />
        <rect x="101" y="-13" width="18" height="26" rx="2" fill="#000000" stroke="#85858F" strokeWidth={2} />
        <circle cx="8" cy="-19" r="2.5" fill="#E8E8E8" />
        <circle cx="8" cy="19" r="2.5" fill="#E8E8E8" />
        <circle cx="123" cy="-19" r="2.5" fill="#E8E8E8" />
        <circle cx="123" cy="19" r="2.5" fill="#E8E8E8" />
      </g>

      <g>
        <circle cx="180" cy="330" r="35" fill="#343442" stroke="#A00000" strokeWidth={6} />
        <circle cx="180" cy="330" r="19" fill="#000000" stroke="#85858F" strokeWidth={2} />
        <circle cx="180" cy="330" r="7" fill="#A00000" />
      </g>

      <g>
        <circle
          cx="330"
          cy="325"
          r="40"
          fill="none"
          stroke="#85858F"
          strokeWidth={5}
          strokeDasharray="7 6"
        />
        <circle cx="330" cy="325" r="25" fill="#343442" stroke="#E8E8E8" strokeWidth={3} />
        <circle cx="330" cy="325" r="9" fill="#000000" />
        <line
          x1="330"
          y1="325"
          x2="358"
          y2="360"
          stroke="#E8E8E8"
          strokeWidth={8}
          strokeLinecap="round"
        />
        <rect
          x="343"
          y="357"
          width="45"
          height="11"
          rx="3"
          fill="#000000"
          stroke="#85858F"
          strokeWidth={2.5}
        />
      </g>

      <g transform="translate(459 150) rotate(-10)">
        <rect
          x="-17"
          y="-11"
          width="34"
          height="22"
          rx="4"
          fill="#000000"
          stroke="#A00000"
          strokeWidth={2.5}
        />
        <rect x="-11" y="-6" width="22" height="4" rx="1" fill="#E8E8E8" opacity={0.8} />
        <rect x="-11" y="1" width="14" height="3" rx="1" fill="#A00000" />
      </g>

      <g filter="url(#hero-bloom)">
        <circle cx="470" cy="203" r="12" fill="#E8E8E8" />
        <circle cx="470" cy="203" r="21" fill="none" stroke="#A00000" strokeWidth={3} />
      </g>

      <g opacity="0.7">
        <path
          d="M112 322 L42 303"
          stroke="#A00000"
          strokeWidth={4}
          strokeLinecap="round"
        />
        <path
          d="M105 344 L26 346"
          stroke="#85858F"
          strokeWidth={3}
          strokeLinecap="round"
        />
        <path
          d="M558 276 L644 258"
          stroke="#85858F"
          strokeWidth={3}
          strokeLinecap="round"
        />
        <path
          d="M570 302 L658 311"
          stroke="#A00000"
          strokeWidth={4}
          strokeLinecap="round"
        />
      </g>

      <rect x="0" y="416" width="680" height="84" fill="url(#hero-fade)" />
    </svg>
  )
}
