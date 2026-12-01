// Styles for DOM the widgets create themselves. Injected once; colours come from the design tokens.
const STYLE_ID = 'headroom-widget-styles';

const CSS = `
.hr-plot { position: relative; display: flex; flex-direction: column; gap: 6px; }
.hr-plot__area { position: relative; height: var(--hr-plot-height, 360px); border-radius: 10px; background: var(--plot); overflow: hidden; touch-action: none; }
.hr-plot__canvas { position: absolute; inset: 0; width: 100%; height: 100%; display: block; }
.hr-plot__db { position: absolute; right: 8px; transform: translateY(-50%); font: 11px var(--font-mono); color: var(--label); pointer-events: none; }
.hr-plot__freqs { position: relative; height: 16px; }
.hr-plot__freq { position: absolute; top: 0; transform: translateX(-50%); font: 11px var(--font-mono); color: var(--label); white-space: nowrap; }
.hr-plot__node { position: absolute; width: 44px; height: 44px; margin: -22px 0 0 -22px; padding: 0; border: 0; background: transparent; cursor: grab; display: flex; align-items: center; justify-content: center; touch-action: none; }
.hr-plot__node:active { cursor: grabbing; }
.hr-plot__node:focus-visible { outline: none; }
.hr-plot__node span { width: 26px; height: 26px; border-radius: 50%; display: flex; align-items: center; justify-content: center; font: 600 12px var(--font-mono); background: var(--panel-2); border: 2px solid var(--band, var(--muted)); color: var(--band, var(--text)); transition: transform 120ms; }
.hr-plot__node[aria-selected="true"] span { width: 30px; height: 30px; background: var(--band, var(--b)); border-color: var(--band, var(--b)); color: var(--on-band, var(--on-b)); box-shadow: 0 0 0 6px color-mix(in srgb, var(--band, var(--b)) 22%, transparent); }
.hr-plot__node:focus-visible span { outline: 2px solid var(--focus); outline-offset: 3px; }
.hr-plot__marker { position: absolute; transform: translateX(-50%); padding: 2px 7px; border-radius: 6px; background: var(--panel-2); border: 1px solid currentColor; font: 500 11px var(--font-mono); white-space: nowrap; pointer-events: none; }
.hr-meter { display: flex; align-items: center; gap: 10px; }
.hr-meter__canvas { flex: 1; min-width: 80px; height: 12px; display: block; }
.hr-meter__text { font: 12px var(--font-mono); color: var(--muted); font-variant-numeric: tabular-nums; white-space: nowrap; min-width: 9.5em; text-align: right; }
@media (prefers-reduced-motion: reduce) { .hr-plot__node span { transition: none; } }
`;

export function ensureWidgetStyles(): void {
  if (document.getElementById(STYLE_ID)) return;
  const style = document.createElement('style');
  style.id = STYLE_ID;
  style.textContent = CSS;
  document.head.appendChild(style);
}
