import { t } from '../i18n';
import type { AudioEngine } from '../engine';
import { gainToDb } from '../decibels';
import { clamp } from '../scales';
import { ensureWidgetStyles } from './styles';
import { readTheme, watchTheme, withAlpha, type Theme } from './theme';

const FLOOR_DB = -60;
/** Matches the limiter ceiling (limiterDsp DEFAULT_LIMITER). */
const CEILING_DB = -1;
const RMS_TIME_CONSTANT_S = 0.3;
const PEAK_HOLD_S = 1.5;
const PEAK_FALL_DB_PER_S = 20;
const TEXT_INTERVAL_MS = 250;

/** Output level meter: RMS bar, peak line, peak hold, limiter ceiling mark (ADR-0010). */
export class LevelMeter {
  private readonly canvas: HTMLCanvasElement;
  private readonly g: CanvasRenderingContext2D;
  private readonly text: HTMLSpanElement;
  private readonly samples = new Float32Array(2048);
  private readonly stopWatchingTheme: () => void;
  private readonly resizeObserver: ResizeObserver;
  private theme: Theme;
  private width = 0;
  private height = 0;
  private rmsDb = -Infinity;
  private holdDb = -Infinity;
  private holdUntil = 0;
  private lastPeakDb = -Infinity;
  private lastTextTime = 0;
  private lastFrameTime = 0;
  private frame = 0;
  private disposed = false;

  constructor(
    private readonly engine: AudioEngine,
    private readonly host: HTMLElement,
  ) {
    ensureWidgetStyles();
    this.theme = readTheme(host);
    host.classList.add('hr-meter');
    this.canvas = document.createElement('canvas');
    this.canvas.className = 'hr-meter__canvas';
    this.canvas.setAttribute('aria-hidden', 'true');
    this.g = this.canvas.getContext('2d')!;
    this.text = document.createElement('span');
    this.text.className = 'hr-meter__text';
    this.text.textContent = t('silent');
    host.append(this.canvas, this.text);

    this.stopWatchingTheme = watchTheme(() => (this.theme = readTheme(this.host)));
    this.resizeObserver = new ResizeObserver(() => this.resize());
    this.resizeObserver.observe(this.canvas);
    this.resize();
    this.frame = requestAnimationFrame(this.draw);
  }

  dispose(): void {
    this.disposed = true;
    cancelAnimationFrame(this.frame);
    this.resizeObserver.disconnect();
    this.stopWatchingTheme();
    this.host.replaceChildren();
    this.host.classList.remove('hr-meter');
  }

  private resize(): void {
    const rect = this.canvas.getBoundingClientRect();
    const dpr = window.devicePixelRatio || 1;
    this.width = Math.max(1, Math.round(rect.width));
    this.height = Math.max(1, Math.round(rect.height));
    this.canvas.width = Math.round(this.width * dpr);
    this.canvas.height = Math.round(this.height * dpr);
    this.g.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  private readonly draw = (time: number): void => {
    if (this.disposed) return;
    const dt = this.lastFrameTime ? Math.min(0.1, (time - this.lastFrameTime) / 1000) : 0;
    this.lastFrameTime = time;

    const analyser = this.engine.getAnalysers()?.output;
    let peakDb = -Infinity;
    if (analyser) {
      analyser.getFloatTimeDomainData(this.samples);
      let peak = 0;
      let sum = 0;
      for (const s of this.samples) {
        const a = Math.abs(s);
        if (a > peak) peak = a;
        sum += s * s;
      }
      peakDb = peak > 0 ? gainToDb(peak) : -Infinity;
      const blockRmsDb = sum > 0 ? 10 * Math.log10(sum / this.samples.length) : -Infinity;
      const k = dt > 0 ? 1 - Math.exp(-dt / RMS_TIME_CONSTANT_S) : 1;
      this.rmsDb = Number.isFinite(this.rmsDb) && Number.isFinite(blockRmsDb)
        ? this.rmsDb + (blockRmsDb - this.rmsDb) * k
        : blockRmsDb;
    }

    if (peakDb >= this.holdDb) {
      this.holdDb = peakDb;
      this.holdUntil = time + PEAK_HOLD_S * 1000;
    } else if (time > this.holdUntil) {
      this.holdDb -= PEAK_FALL_DB_PER_S * dt;
    }
    this.lastPeakDb = peakDb;

    this.paint();
    if (time - this.lastTextTime > TEXT_INTERVAL_MS) {
      this.lastTextTime = time;
      this.text.textContent = Number.isFinite(this.rmsDb) && this.rmsDb > FLOOR_DB
        ? t('meter', fmt(this.rmsDb), fmt(this.holdDb))
        : t('silent');
    }
    this.frame = requestAnimationFrame(this.draw);
  };

  private paint(): void {
    const g = this.g;
    const w = this.width;
    const h = this.height;
    const x = (db: number) => clamp((db - FLOOR_DB) / -FLOOR_DB, 0, 1) * w;
    g.clearRect(0, 0, w, h);
    g.fillStyle = this.theme.line;
    g.fillRect(0, 0, w, h);
    if (Number.isFinite(this.rmsDb)) {
      g.fillStyle = withAlpha(this.theme.muted, 0.8);
      g.fillRect(0, 0, x(this.rmsDb), h);
    }
    if (Number.isFinite(this.lastPeakDb)) {
      g.fillStyle = withAlpha(this.theme.text, 0.35);
      g.fillRect(0, h * 0.35, x(this.lastPeakDb), h * 0.3);
    }
    if (Number.isFinite(this.holdDb) && this.holdDb > FLOOR_DB) {
      g.fillStyle = this.theme.text;
      g.fillRect(x(this.holdDb) - 1, 0, 2, h);
    }
    g.fillStyle = this.theme.bad;
    g.fillRect(x(CEILING_DB) - 1, 0, 2, h);
  }
}

function fmt(db: number): string {
  if (!Number.isFinite(db)) return '−∞';
  const value = Math.abs(db).toFixed(1);
  return db < 0 ? `−${value}` : value;
}
