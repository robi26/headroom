/** Colours and fonts the widgets draw with, read from the design tokens (ADR-0005, ADR-0010). */
export interface Theme {
  a: string;
  b: string;
  text: string;
  muted: string;
  label: string;
  line: string;
  lineStrong: string;
  plot: string;
  bad: string;
  good: string;
  near: string;
  fontMono: string;
  /** Colours of EQ bands 1-5. */
  bands: string[];
}

export function readTheme(element: Element): Theme {
  const style = getComputedStyle(element);
  const token = (name: string, fallback: string) => style.getPropertyValue(name).trim() || fallback;
  return {
    a: token('--a', '#6CA6E8'),
    b: token('--b', '#F2A53A'),
    text: token('--text', '#E6E9EF'),
    muted: token('--muted', '#A3ACBA'),
    label: token('--label', '#8C96A8'),
    line: token('--line', '#242A34'),
    lineStrong: token('--line-strong', '#2F3643'),
    plot: token('--plot', '#0D1015'),
    bad: token('--bad', '#F06A5B'),
    good: token('--good', '#3FC1A5'),
    near: token('--near', '#F2C46A'),
    fontMono: token('--font-mono', 'ui-monospace, monospace'),
    bands: [
      token('--band-1', '#4CC38A'),
      token('--band-2', '#45C1D1'),
      token('--band-3', '#A193F5'),
      token('--band-4', '#EE84B0'),
      token('--band-5', '#C3D85A'),
    ],
  };
}

/** Calls `onChange` when the theme switches (data-theme attribute or OS colour scheme). Returns a stop function. */
export function watchTheme(onChange: () => void): () => void {
  const observer = new MutationObserver(onChange);
  observer.observe(document.documentElement, { attributes: true, attributeFilter: ['data-theme', 'class'] });
  const media = window.matchMedia('(prefers-color-scheme: dark)');
  media.addEventListener('change', onChange);
  return () => {
    observer.disconnect();
    media.removeEventListener('change', onChange);
  };
}

/** Same colour with an alpha, for hex (#RGB / #RRGGBB) or any CSS colour via color-mix. */
export function withAlpha(colour: string, alpha: number): string {
  const hex = colour.trim().match(/^#([0-9a-f]{3}|[0-9a-f]{6})$/i);
  if (hex) {
    const value = hex[1]!.length === 3 ? hex[1]!.replace(/./g, (c) => c + c) : hex[1]!;
    const n = parseInt(value, 16);
    return `rgba(${(n >> 16) & 255}, ${(n >> 8) & 255}, ${n & 255}, ${alpha})`;
  }
  return `color-mix(in srgb, ${colour} ${Math.round(alpha * 100)}%, transparent)`;
}

/** Colour of band `index` (cycles if there are ever more bands than colours). */
export function bandColour(theme: Theme, index: number): string {
  return theme.bands[index % theme.bands.length] ?? theme.b;
}
