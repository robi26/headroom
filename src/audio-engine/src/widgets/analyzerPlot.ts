import type { AudioEngine } from '../engine';
import { bandLevels, layoutBands, type BandLayout } from '../rta';
import { clamp, clampBand, describeBand, freqToUnit, GAIN_MAX_DB, ISO_CENTRES, Q_MAX, Q_MIN, unitToFreq } from '../scales';
import type { MarkerTone, PlotMarker, PlotOptions, ProcessorSpec } from '../types';
import { ensureWidgetStyles } from './styles';
import { bandColour, readTheme, watchTheme, withAlpha, type Theme } from './theme';
import { throttle } from './throttle';

/** The .NET side: a DotNetObjectReference with OnBandSelected/OnBandChanged/OnBandChangeEnded. */
export interface PlotListener {
  invokeMethodAsync(method: string, ...args: unknown[]): Promise<unknown>;
}

/** Spectrum scale: band levels in dBFS (pink noise at the reference level sits around -36). */
export const SPECTRUM_TOP_DB = -6;
export const SPECTRUM_BOTTOM_DB = -78;
/** The EQ scale (±18 dB) uses this share of half the plot height. */
const EQ_SCALE = 0.9;
const EQ_GRID_DB = [-12, -6, 0, 6, 12];
const PEAK_DECAY_DB_PER_SECOND = 12;
/** How often drag updates reach .NET; audio and drawing update every frame regardless (ADR-0010). */
const NOTIFY_INTERVAL_MS = 50;
const WHEEL_END_DELAY_MS = 250;

/**
 * Spectrum analyzer with EQ curve and draggable band nodes (ADR-0010).
 *
 * Spectra and curves are drawn on a canvas every animation frame; band nodes are real buttons
 * (focusable, ARIA sliders, arrow-key operable) positioned over it. When `editable`, the plot owns
 * the chain of path B: dragging a node changes the audio in the same frame and reports the new
 * values to .NET, throttled, plus a final call when the gesture ends.
 */
export class AnalyzerPlot {
  private readonly area: HTMLDivElement;
  private readonly canvas: HTMLCanvasElement;
  private readonly g: CanvasRenderingContext2D;
  private readonly freqRow: HTMLDivElement;
  private readonly dbLabels: HTMLSpanElement[] = [];
  private markerLabels: HTMLSpanElement[] = [];
  private nodes: HTMLButtonElement[] = [];
  private bands: ProcessorSpec[];
  private selected: number;
  private options: PlotOptions;
  private theme: Theme;
  private readonly stopWatchingTheme: () => void;
  private readonly resizeObserver: ResizeObserver;

  private width = 0;
  private height = 0;
  private columns = new Float32Array(0);
  private layout: BandLayout | null = null;
  private bins = new Float32Array(0);
  private scratch = new Float64Array(0);
  private levelsA = new Float32Array(0);
  private levelsB = new Float32Array(0);
  private peaksA = new Float32Array(0);
  private peaksB = new Float32Array(0);
  private curve = new Float32Array(0);
  private bandCurve = new Float32Array(0);
  private prefixCurve = new Float32Array(0);
  private referenceCurve = new Float32Array(0);

  private frame = 0;
  private lastFrameTime = 0;
  private disposed = false;
  private drag: { index: number; dx: number; dy: number; pointerId: number } | null = null;
  private wheelEndTimer: ReturnType<typeof setTimeout> | null = null;
  private readonly notifyChange = throttle((index: number) => this.send('OnBandChanged', index, this.bands[index]), NOTIFY_INTERVAL_MS);

  constructor(
    private readonly engine: AudioEngine,
    private readonly host: HTMLElement,
    private readonly listener: PlotListener | null,
    options: PlotOptions,
    bands: ProcessorSpec[],
    selected: number,
  ) {
    ensureWidgetStyles();
    this.options = { ...options };
    this.bands = bands.map(clampBand);
    this.selected = clamp(selected, 0, Math.max(0, this.bands.length - 1));
    this.theme = readTheme(host);

    host.classList.add('hr-plot');
    this.area = append(host, 'div', 'hr-plot__area');
    this.area.setAttribute('role', 'group');
    this.area.setAttribute('aria-label', options.editable ? 'Spectrum and EQ curve. Use the band buttons to adjust the EQ.' : 'Spectrum');
    this.canvas = append(this.area, 'canvas', 'hr-plot__canvas');
    this.canvas.setAttribute('aria-hidden', 'true');
    this.g = this.canvas.getContext('2d')!;
    this.freqRow = append(host, 'div', 'hr-plot__freqs');
    this.freqRow.setAttribute('aria-hidden', 'true');
    for (const centre of ISO_CENTRES) {
      const label = append(this.freqRow, 'span', 'hr-plot__freq');
      label.textContent = centre.label;
      label.style.left = `${freqToUnit(centre.hz) * 100}%`;
    }

    this.buildDbLabels();
    this.buildNodes();
    this.buildMarkers();
    if (this.options.editable) this.engine.setChain(this.chain());
    this.area.addEventListener('wheel', this.onWheel, { passive: false });

    this.stopWatchingTheme = watchTheme(() => {
      this.theme = readTheme(this.host);
      this.buildMarkers();
    });
    this.resizeObserver = new ResizeObserver(() => this.resize());
    this.resizeObserver.observe(this.area);
    this.resize();
    this.frame = requestAnimationFrame(this.draw);
  }

  /** Replaces the bands, e.g. after a change made in .NET (slider, filter type, add/remove). */
  setBands(bands: ProcessorSpec[], selected: number): void {
    this.bands = bands.map(clampBand);
    this.selected = clamp(selected, 0, Math.max(0, this.bands.length - 1));
    if (this.options.editable) this.engine.setChain(this.chain());
    if (this.nodes.length !== this.bands.length) this.buildNodes();
    this.positionNodes();
  }

  setSelected(index: number): void {
    this.selected = clamp(index, 0, Math.max(0, this.bands.length - 1));
    this.nodes.forEach((node, i) => node.setAttribute('aria-selected', String(i === this.selected)));
  }

  setOptions(options: PlotOptions): void {
    const relayout = options.smoothingOctaves !== this.options.smoothingOctaves;
    const rebuild = options.editable !== this.options.editable || options.showCurve !== this.options.showCurve;
    const rechain = options.editable && (!this.options.editable || !sameBands(options.prefix, this.options.prefix));
    this.options = { ...options };
    if (rechain) this.engine.setChain(this.chain());
    if (rebuild) {
      this.buildDbLabels();
      this.buildNodes();
    }
    this.buildMarkers();
    if (relayout) this.resize();
  }

  dispose(): void {
    this.disposed = true;
    cancelAnimationFrame(this.frame);
    this.notifyChange.cancel();
    if (this.wheelEndTimer) clearTimeout(this.wheelEndTimer);
    this.resizeObserver.disconnect();
    this.stopWatchingTheme();
    this.area.removeEventListener('wheel', this.onWheel);
    this.host.replaceChildren();
    this.host.classList.remove('hr-plot');
  }

  // ---------------------------------------------------------------- layout

  private resize(): void {
    const rect = this.area.getBoundingClientRect();
    const dpr = window.devicePixelRatio || 1;
    this.width = Math.max(1, Math.round(rect.width));
    this.height = Math.max(1, Math.round(rect.height));
    this.canvas.width = Math.round(this.width * dpr);
    this.canvas.height = Math.round(this.height * dpr);
    this.g.setTransform(dpr, 0, 0, dpr, 0, 0);

    const count = this.width;
    this.columns = new Float32Array(count);
    for (let i = 0; i < count; i++) this.columns[i] = unitToFreq((i + 0.5) / count);

    const analysers = this.engine.getAnalysers();
    const fftSize = analysers?.a.fftSize ?? 8192;
    this.layout = layoutBands(this.columns, this.options.smoothingOctaves, this.engine.sampleRate, fftSize);
    this.bins = new Float32Array(fftSize / 2);
    this.scratch = new Float64Array(fftSize / 2 + 1);
    this.levelsA = new Float32Array(count);
    this.levelsB = new Float32Array(count);
    this.peaksA = new Float32Array(count).fill(-Infinity);
    this.peaksB = new Float32Array(count).fill(-Infinity);
    this.curve = new Float32Array(count);
    this.bandCurve = new Float32Array(count);
    this.prefixCurve = new Float32Array(count);
    this.referenceCurve = new Float32Array(count);
    this.positionNodes();
    this.positionDbLabels();
    this.positionMarkers();
  }

  private buildDbLabels(): void {
    this.dbLabels.forEach((label) => label.remove());
    this.dbLabels.length = 0;
    if (!this.options.showCurve) return;
    for (const db of EQ_GRID_DB) {
      const label = append(this.area, 'span', 'hr-plot__db');
      label.textContent = db > 0 ? `+${db}` : db < 0 ? `−${-db}` : '0';
      label.setAttribute('aria-hidden', 'true');
      label.dataset['db'] = String(db);
      this.dbLabels.push(label);
    }
    this.positionDbLabels();
  }

  private positionDbLabels(): void {
    for (const label of this.dbLabels) label.style.top = `${this.eqY(Number(label.dataset['db']))}px`;
  }

  /** Marker labels are DOM (crisp text); their lines are drawn on the canvas. */
  private buildMarkers(): void {
    this.markerLabels.forEach((label) => label.remove());
    this.markerLabels = (this.options.markers ?? []).map((marker) => {
      const label = append(this.area, 'span', 'hr-plot__marker');
      label.textContent = marker.label;
      label.setAttribute('aria-hidden', 'true');
      label.style.color = this.toneColour(marker.tone);
      return label;
    });
    this.positionMarkers();
  }

  /** Labels sit at the top, one row per marker so neighbours never overlap, kept inside the plot. */
  private positionMarkers(): void {
    const markers = this.options.markers ?? [];
    this.markerLabels.forEach((label, i) => {
      const marker = markers[i];
      if (!marker) return;
      const half = label.offsetWidth / 2;
      const x = freqToUnit(marker.frequencyHz) * this.width;
      label.style.left = `${clamp(x, half + 4, Math.max(half + 4, this.width - half - 4))}px`;
      label.style.top = `${8 + i * 28}px`;
    });
  }

  private toneColour(tone: MarkerTone): string {
    return tone === 'good' ? this.theme.good : tone === 'near' ? this.theme.near : tone === 'bad' ? this.theme.bad : this.theme.text;
  }

  private buildNodes(): void {
    this.nodes.forEach((node) => node.remove());
    this.nodes = [];
    if (!this.options.editable) return;
    this.bands.forEach((_, index) => {
      const node = append(this.area, 'button', 'hr-plot__node');
      node.type = 'button';
      node.setAttribute('role', 'slider');
      node.setAttribute('aria-valuemin', String(-GAIN_MAX_DB));
      node.setAttribute('aria-valuemax', String(GAIN_MAX_DB));
      node.setAttribute('aria-roledescription', 'EQ band');
      append(node, 'span', '').textContent = String(index + 1);
      node.style.setProperty('--band', `var(--band-${(index % 5) + 1})`);
      node.addEventListener('pointerdown', (e) => this.onPointerDown(e, index));
      node.addEventListener('pointermove', this.onPointerMove);
      node.addEventListener('pointerup', this.onPointerUp);
      node.addEventListener('pointercancel', this.onPointerUp);
      node.addEventListener('keydown', (e) => this.onKeyDown(e, index));
      node.addEventListener('focus', () => this.select(index));
      this.nodes.push(node);
    });
    this.positionNodes();
  }

  private positionNodes(): void {
    this.nodes.forEach((node, i) => {
      const band = this.bands[i];
      if (!band) return;
      node.style.left = `${freqToUnit(band.frequencyHz) * this.width}px`;
      node.style.top = `${clamp(this.eqY(band.gainDb), 10, this.height - 10)}px`;
      node.setAttribute('aria-selected', String(i === this.selected));
      node.setAttribute('aria-valuenow', band.gainDb.toFixed(1));
      node.setAttribute('aria-valuetext', describeBand(i, band));
      node.setAttribute('aria-label', `Band ${i + 1}`);
    });
  }

  // ---------------------------------------------------------------- interaction

  private select(index: number): void {
    if (index === this.selected) return;
    this.setSelected(index);
    this.send('OnBandSelected', index);
  }

  /** Path B's chain: the hidden prefix, if any, then the user's bands. */
  private chain(): ProcessorSpec[] {
    return [...(this.options.prefix ?? []), ...this.bands];
  }

  private changeBand(index: number, band: ProcessorSpec): void {
    this.bands[index] = clampBand(band);
    this.engine.setChain(this.chain());
    this.positionNodes();
    this.notifyChange.call(index);
  }

  private endChange(index: number): void {
    this.notifyChange.flush();
    this.send('OnBandChangeEnded', index, this.bands[index]);
  }

  private onPointerDown(e: PointerEvent, index: number): void {
    if (e.button !== 0) return;
    e.preventDefault();
    const node = this.nodes[index]!;
    node.focus();
    this.select(index);
    node.setPointerCapture(e.pointerId);
    const rect = this.area.getBoundingClientRect();
    const band = this.bands[index]!;
    this.drag = {
      index,
      pointerId: e.pointerId,
      dx: e.clientX - rect.left - freqToUnit(band.frequencyHz) * this.width,
      dy: e.clientY - rect.top - this.eqY(band.gainDb),
    };
  }

  private readonly onPointerMove = (e: PointerEvent): void => {
    const drag = this.drag;
    if (!drag || e.pointerId !== drag.pointerId) return;
    const rect = this.area.getBoundingClientRect();
    const x = clamp(e.clientX - rect.left - drag.dx, 0, this.width);
    const y = clamp(e.clientY - rect.top - drag.dy, 0, this.height);
    const band = this.bands[drag.index]!;
    this.changeBand(drag.index, {
      ...band,
      frequencyHz: roundFrequency(unitToFreq(x / this.width)),
      gainDb: this.options.lockGain ? band.gainDb : Math.round(this.eqDb(y) * 10) / 10,
    });
  };

  private readonly onPointerUp = (e: PointerEvent): void => {
    const drag = this.drag;
    if (!drag || e.pointerId !== drag.pointerId) return;
    this.drag = null;
    this.endChange(drag.index);
  };

  private onKeyDown(e: KeyboardEvent, index: number): void {
    const band = this.bands[index]!;
    const coarse = e.shiftKey;
    let next: ProcessorSpec | null = null;
    switch (e.key) {
      case 'ArrowLeft':
      case 'ArrowRight': {
        const octaves = (coarse ? 1 / 3 : 1 / 24) * (e.key === 'ArrowLeft' ? -1 : 1);
        next = { ...band, frequencyHz: roundFrequency(band.frequencyHz * Math.pow(2, octaves)) };
        break;
      }
      case 'ArrowUp':
      case 'ArrowDown': {
        if (this.options.lockGain) break;
        const step = (coarse ? 3 : 0.5) * (e.key === 'ArrowDown' ? -1 : 1);
        next = { ...band, gainDb: Math.round((band.gainDb + step) * 10) / 10 };
        break;
      }
      case 'PageUp':
      case 'PageDown':
        if (band.kind === 'peaking' && !this.options.lockQ) next = { ...band, q: roundQ(band.q * Math.pow(2, e.key === 'PageUp' ? 1 / 6 : -1 / 6)) };
        break;
    }
    if (!next) return;
    e.preventDefault();
    this.changeBand(index, next);
    this.endChange(index);
  }

  private readonly onWheel = (e: WheelEvent): void => {
    if (!this.options.editable || this.options.lockQ) return;
    const index = this.selected;
    const band = this.bands[index];
    if (!band || band.kind !== 'peaking') return;
    e.preventDefault();
    this.changeBand(index, { ...band, q: roundQ(clamp(band.q * Math.pow(2, -e.deltaY * 0.002), Q_MIN, Q_MAX)) });
    if (this.wheelEndTimer) clearTimeout(this.wheelEndTimer);
    this.wheelEndTimer = setTimeout(() => this.endChange(index), WHEEL_END_DELAY_MS);
  };

  private send(method: string, ...args: unknown[]): void {
    if (this.disposed || !this.listener) return;
    // The component may already be gone; a rejected call is not an error here.
    this.listener.invokeMethodAsync(method, ...args).catch(() => {});
  }

  // ---------------------------------------------------------------- drawing

  private readonly draw = (time: number): void => {
    if (this.disposed) return;
    const dt = this.lastFrameTime ? Math.min(0.1, (time - this.lastFrameTime) / 1000) : 0;
    this.lastFrameTime = time;

    const g = this.g;
    g.clearRect(0, 0, this.width, this.height);
    this.drawGrid();

    const analysers = this.engine.getAnalysers();
    if (analysers && this.layout) {
      if (this.options.showB) this.drawSpectrum(analysers.b, this.levelsB, this.peaksB, dt, this.theme.b, true);
      if (this.options.showA) this.drawSpectrum(analysers.a, this.levelsA, this.peaksA, dt, this.theme.a, false);
    }

    const { prefix, reference, fromSettings } = this.options;
    if (this.options.showCurve && (prefix || reference || fromSettings)) {
      this.drawFromSettings(prefix ?? [], reference ?? null);
    } else if (this.options.showCurve && this.engine.getChainResponse(this.columns, this.curve)) {
      if (this.options.showBands !== false) this.drawBands();
      this.strokeCurve(this.curve, this.theme.text, 2.5, []);
    }

    this.drawMarkers(this.options.markers ?? []);
    this.frame = requestAnimationFrame(this.draw);
  };

  private drawGrid(): void {
    const g = this.g;
    g.lineWidth = 1;
    g.strokeStyle = this.theme.line;
    g.beginPath();
    for (const centre of ISO_CENTRES) {
      const x = Math.round(freqToUnit(centre.hz) * this.width) + 0.5;
      g.moveTo(x, 0);
      g.lineTo(x, this.height);
    }
    if (this.options.showCurve) {
      for (const db of EQ_GRID_DB) {
        if (db === 0) continue;
        const y = Math.round(this.eqY(db)) + 0.5;
        g.moveTo(0, y);
        g.lineTo(this.width, y);
      }
    }
    g.stroke();
    if (this.options.showCurve) {
      g.strokeStyle = this.theme.lineStrong;
      g.beginPath();
      const y = Math.round(this.eqY(0)) + 0.5;
      g.moveTo(0, y);
      g.lineTo(this.width, y);
      g.stroke();
    }
  }

  private drawSpectrum(
    analyser: AnalyserNode,
    levels: Float32Array,
    peaks: Float32Array,
    dt: number,
    colour: string,
    filled: boolean,
  ): void {
    analyser.getFloatFrequencyData(this.bins);
    bandLevels(this.bins, this.layout!, levels, this.scratch);
    const g = this.g;

    g.beginPath();
    for (let i = 0; i < levels.length; i++) {
      const y = this.spectrumY(levels[i] ?? -Infinity);
      if (i === 0) g.moveTo(0, y);
      else g.lineTo(i, y);
    }
    if (filled) {
      g.strokeStyle = withAlpha(colour, 0.45);
      g.lineWidth = 1;
      g.stroke();
      g.lineTo(this.width, this.height);
      g.lineTo(0, this.height);
      g.closePath();
      // Fainter under coloured band curves, so the bands stay readable.
      g.fillStyle = withAlpha(colour, this.options.showCurve && this.options.showBands !== false ? 0.07 : 0.16);
      g.fill();
    } else {
      g.strokeStyle = colour;
      g.lineWidth = 1.5;
      g.stroke();
    }

    if (!this.options.peakHold) return;
    const decay = PEAK_DECAY_DB_PER_SECOND * dt;
    g.beginPath();
    for (let i = 0; i < levels.length; i++) {
      const level = levels[i] ?? -Infinity;
      const peak = Math.max(level, (peaks[i] ?? -Infinity) - decay);
      peaks[i] = peak;
      const y = this.spectrumY(peak);
      if (i === 0) g.moveTo(0, y);
      else g.lineTo(i, y);
    }
    g.strokeStyle = withAlpha(colour, 0.5);
    g.lineWidth = 1;
    g.stroke();
  }

  /**
   * Each band's own response as a coloured area between 0 dB and its curve, so overlapping
   * bands stay visible under the summed curve. The selected band is drawn last and strongest.
   */
  private drawBands(): void {
    const count = this.engine.getChain().length;
    const order = [...Array(count).keys()].filter((i) => i !== this.selected);
    if (this.selected < count) order.push(this.selected);

    const g = this.g;
    const zero = this.eqY(0);
    for (const index of order) {
      if (!this.engine.getBandResponse(index, this.columns, this.bandCurve)) continue;
      const colour = bandColour(this.theme, index);
      const selected = index === this.selected && this.options.editable;

      g.beginPath();
      g.moveTo(0, zero);
      for (let i = 0; i < this.bandCurve.length; i++) g.lineTo(i, this.eqY(this.bandCurve[i] ?? 0));
      g.lineTo(this.width, zero);
      g.closePath();
      g.fillStyle = withAlpha(colour, selected ? 0.42 : 0.24);
      g.fill();

      this.strokeCurve(this.bandCurve, withAlpha(colour, selected ? 1 : 0.75), selected ? 1.75 : 1.25, []);
    }
  }

  /**
   * Curves computed from the settings, not read from the chain (which may hold a hidden prefix, or
   * another EQ altogether): the user's bands and their sum; with showPrefix also the hidden prefix
   * (dashed) and what is left after both, as an area; and a reference curve, dashed in the A colour.
   */
  private drawFromSettings(prefix: ProcessorSpec[], reference: ProcessorSpec[] | null): void {
    if (!this.engine.getSpecResponse(this.bands, this.columns, this.curve)) return;
    if (reference && this.engine.getSpecResponse(reference, this.columns, this.referenceCurve)) {
      this.strokeCurve(this.referenceCurve, this.theme.a, 2, [7, 5]);
    }
    if (prefix.length > 0 && this.options.showPrefix && this.engine.getSpecResponse(prefix, this.columns, this.prefixCurve)) {
      const left = this.bandCurve;
      for (let i = 0; i < left.length; i++) left[i] = (this.prefixCurve[i] ?? 0) + (this.curve[i] ?? 0);
      this.fillCurve(left, withAlpha(this.theme.near, 0.3));
      this.strokeCurve(left, this.theme.near, 1.5, []);
      this.strokeCurve(this.prefixCurve, this.theme.bad, 2, [7, 5]);
    } else if (this.options.showBands !== false) {
      this.bands.forEach((band, index) => {
        if (!this.engine.getSpecResponse([band], this.columns, this.bandCurve)) return;
        const colour = bandColour(this.theme, index);
        const selected = index === this.selected && this.options.editable;
        this.fillCurve(this.bandCurve, withAlpha(colour, selected ? 0.42 : 0.24));
        this.strokeCurve(this.bandCurve, withAlpha(colour, selected ? 1 : 0.75), selected ? 1.75 : 1.25, []);
      });
    }
    this.strokeCurve(this.curve, this.theme.text, 2.5, []);
  }

  /** Area between 0 dB and a curve. */
  private fillCurve(values: Float32Array, colour: string): void {
    const g = this.g;
    const zero = this.eqY(0);
    g.beginPath();
    g.moveTo(0, zero);
    for (let i = 0; i < values.length; i++) g.lineTo(i, this.eqY(values[i] ?? 0));
    g.lineTo(this.width, zero);
    g.closePath();
    g.fillStyle = colour;
    g.fill();
  }

  private drawMarkers(markers: PlotMarker[]): void {
    const g = this.g;
    for (const marker of markers) {
      const x = Math.round(freqToUnit(marker.frequencyHz) * this.width) + 0.5;
      g.beginPath();
      g.moveTo(x, 0);
      g.lineTo(x, this.height);
      g.setLineDash(marker.dashed ? [6, 5] : []);
      g.strokeStyle = this.toneColour(marker.tone);
      g.lineWidth = 2;
      g.stroke();
    }
    g.setLineDash([]);
  }

  private strokeCurve(values: Float32Array, colour: string, width: number, dash: number[]): void {
    const g = this.g;
    g.beginPath();
    for (let i = 0; i < values.length; i++) {
      const y = this.eqY(values[i] ?? 0);
      if (i === 0) g.moveTo(0, y);
      else g.lineTo(i, y);
    }
    g.setLineDash(dash);
    g.strokeStyle = colour;
    g.lineWidth = width;
    g.lineJoin = 'round';
    g.stroke();
    g.setLineDash([]);
  }

  private eqY(db: number): number {
    const half = this.height / 2;
    return half - (db / GAIN_MAX_DB) * half * EQ_SCALE;
  }

  private eqDb(y: number): number {
    const half = this.height / 2;
    return clamp(((half - y) / (half * EQ_SCALE)) * GAIN_MAX_DB, -GAIN_MAX_DB, GAIN_MAX_DB);
  }

  private spectrumY(db: number): number {
    if (!Number.isFinite(db)) return this.height + 2;
    return clamp(((SPECTRUM_TOP_DB - db) / (SPECTRUM_TOP_DB - SPECTRUM_BOTTOM_DB)) * this.height, -2, this.height + 2);
  }
}

/** Rounds to a sensible resolution: 0.1 Hz below 100 Hz, 1 Hz below 1 kHz, 10 Hz above. */
export function roundFrequency(hz: number): number {
  const step = hz < 100 ? 0.1 : hz < 1000 ? 1 : 10;
  return Math.round(hz / step) * step;
}

function sameBands(a: ProcessorSpec[] | null | undefined, b: ProcessorSpec[] | null | undefined): boolean {
  if (!a || !b) return !a === !b;
  return a.length === b.length && a.every((x, i) => {
    const y = b[i]!;
    return x.kind === y.kind && x.frequencyHz === y.frequencyHz && x.gainDb === y.gainDb && x.q === y.q;
  });
}

export function roundQ(q: number): number {
  return Math.round(q * 100) / 100;
}

function append<K extends keyof HTMLElementTagNameMap>(parent: Element, tag: K, className: string): HTMLElementTagNameMap[K] {
  const element = document.createElement(tag);
  if (className) element.className = className;
  parent.appendChild(element);
  return element;
}
