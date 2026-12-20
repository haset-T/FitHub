import { CommonModule } from '@angular/common';
import { Component, Input, signal } from '@angular/core';

export interface ReportChartItem {
  label: string;
  shortLabel?: string;
  value: number;
  formattedValue: string;
  count?: number;
  subLabel?: string;
}

interface DonutSlice {
  key: string;
  label: string;
  formattedValue: string;
  percent: string;
  subLabel?: string;
  color: string;
  dashArray: string;
  dashOffset: number;
}

interface DonutListRow {
  sliceKey: string | null;
  label: string;
  count?: number;
  subLabel?: string;
  formattedValue: string;
  percent: string;
  color: string;
  isZero: boolean;
}

const DONUT_COLORS = [
  'var(--accent, #2563eb)',
  '#0ea5e9',
  '#10b981',
  '#f59e0b',
  '#8b5cf6',
  '#ec4899',
  '#14b8a6',
  '#f97316'
];

const OTHER_PERIODS_COLOR = '#94a3b8';

@Component({
  selector: 'app-report-chart',
  standalone: true,
  imports: [CommonModule],
  template: `
    @if (items.length === 0 || maxValue <= 0) {
      <div class="chart-empty">{{ emptyMessage }}</div>
    } @else {
      <div class="donut-layout">
        <div class="donut-svg-wrap">
          <svg viewBox="0 0 160 160" class="donut-svg" role="img" [attr.aria-label]="centerLabel + ' ' + centerValue">
            <circle
              cx="80"
              cy="80"
              r="56"
              fill="none"
              stroke="var(--border)"
              stroke-width="22"
              opacity="0.35"
            />
            @for (slice of donutSlices; track slice.key) {
              <circle
                cx="80"
                cy="80"
                r="56"
                fill="none"
                [attr.stroke]="slice.color"
                [attr.stroke-width]="hoveredSlice()?.key === slice.key ? 25 : 22"
                [attr.stroke-dasharray]="slice.dashArray"
                [attr.stroke-dashoffset]="slice.dashOffset"
                stroke-linecap="butt"
                transform="rotate(-90 80 80)"
                class="donut-slice"
                [class.dimmed]="hoveredSlice() !== null && hoveredSlice()?.key !== slice.key"
                tabindex="0"
                [attr.aria-label]="sliceAriaLabel(slice)"
                (mouseenter)="setHoveredSlice(slice)"
                (mouseleave)="clearHoveredSlice()"
                (click)="toggleHoveredSlice(slice)"
                (focus)="setHoveredSlice(slice)"
                (blur)="clearHoveredSlice()"
              />
            }
          </svg>
          <div class="donut-center">
            <span class="donut-center-label">{{ hoveredSlice()?.label ?? centerLabel }}</span>
            <span class="donut-center-value">{{ hoveredSlice()?.formattedValue ?? (centerDisplayValue ?? centerValue) }}</span>
          </div>
          @if (hoveredSlice(); as active) {
            <div class="donut-tooltip">
              <strong>{{ active.label }}</strong>
              @if (active.subLabel) {
                <span>{{ active.subLabel }}</span>
              }
              <span>{{ active.formattedValue }} ({{ active.percent }})</span>
            </div>
          }
        </div>

        @if (showTableHeader) {
          <div class="period-list-box" [class.period-list-box--comfortable]="tableComfort">
            <div class="period-list-head">
              <span>{{ tableColumn1Label }}</span>
              <span class="num">{{ tableColumn2Label }}</span>
              <span class="num">{{ tableColumn3Label }}</span>
            </div>
            <div class="period-list-body">
              @for (row of donutListRows; track row.label) {
                <div
                  class="period-list-row"
                  [class.highlighted]="row.sliceKey !== null && hoveredSlice()?.key === row.sliceKey"
                  tabindex="0"
                  [attr.aria-label]="rowAriaLabel(row)"
                  (mouseenter)="setHoveredByKey(row.sliceKey)"
                  (mouseleave)="clearHoveredSlice()"
                  (click)="toggleHoveredByKey(row.sliceKey)"
                  (focus)="setHoveredByKey(row.sliceKey)"
                  (blur)="clearHoveredSlice()"
                >
                  <span class="period-cell-name">
                    <span
                      class="legend-dot"
                      [style.background]="row.isZero ? 'transparent' : row.color"
                      [class.legend-dot--zero]="row.isZero"
                    ></span>
                    <span class="legend-label" [attr.title]="row.label">{{ row.label }}</span>
                  </span>
                  <span class="num">{{ row.count ?? 0 | number }}</span>
                  <span class="num period-cell-rev">
                    <span>{{ row.formattedValue }}</span>
                    <span class="period-pct">{{ row.percent }}</span>
                  </span>
                </div>
              }
            </div>
            @if (centerValue) {
              <div class="period-list-foot">
                <span>{{ centerLabel }}</span>
                <span class="num">{{ totalCount ?? 0 | number }}</span>
                <span class="num">{{ centerValue }}</span>
              </div>
            }
          </div>
        } @else {
          <ul class="donut-list">
            @for (row of donutListRows; track row.label) {
              <li
                class="donut-row"
                [class.highlighted]="row.sliceKey !== null && hoveredSlice()?.key === row.sliceKey"
                tabindex="0"
                [attr.aria-label]="rowAriaLabel(row)"
                (mouseenter)="setHoveredByKey(row.sliceKey)"
                (mouseleave)="clearHoveredSlice()"
                (click)="toggleHoveredByKey(row.sliceKey)"
                (focus)="setHoveredByKey(row.sliceKey)"
                (blur)="clearHoveredSlice()"
              >
                <span
                  class="legend-dot"
                  [style.background]="row.isZero ? 'transparent' : row.color"
                  [class.legend-dot--zero]="row.isZero"
                ></span>
                <span class="donut-row-main">
                  <span class="legend-label">{{ row.label }}</span>
                  @if (row.subLabel) {
                    <span class="legend-sub">{{ row.subLabel }}</span>
                  }
                </span>
                <span class="legend-value">{{ row.formattedValue }}</span>
                <span class="legend-pct">{{ row.percent }}</span>
              </li>
            }
            @if (centerValue) {
              <li class="donut-row donut-row--total">
                <span class="legend-dot legend-dot--empty"></span>
                <span class="donut-row-main">
                  <span class="legend-label">{{ centerLabel }}</span>
                </span>
                <span class="legend-value">{{ centerValue }}</span>
                <span class="legend-pct">100%</span>
              </li>
            }
          </ul>
        }
      </div>
    }
  `,
  styles: [`
    .chart-empty {
      padding: 24px 12px;
      text-align: center;
      color: var(--text);
      opacity: 0.75;
      font-size: 0.92rem;
    }

    .donut-layout {
      display: grid;
      grid-template-columns: 1fr 1fr;
      align-items: center;
      gap: 24px;
    }

    .donut-svg-wrap {
      position: relative;
      width: 100%;
      max-width: 340px;
      aspect-ratio: 1 / 1;
      justify-self: center;
      container-type: inline-size;
    }

    .donut-svg {
      width: 100%;
      height: 100%;
      display: block;
    }

    .donut-slice {
      cursor: pointer;
      transition: opacity 0.15s ease, stroke-width 0.15s ease;
    }

    .donut-slice.dimmed {
      opacity: 0.4;
    }

    .donut-slice:focus-visible {
      outline: 2px solid var(--text);
      outline-offset: 2px;
    }

    .donut-center {
      position: absolute;
      inset: 0;
      display: flex;
      flex-direction: column;
      align-items: center;
      justify-content: center;
      text-align: center;
      padding: 20px;
      pointer-events: none;
    }

    .donut-center-label {
      font-size: clamp(0.7rem, 5cqi, 0.95rem);
      color: var(--text);
      opacity: 0.75;
      font-weight: 600;
      max-width: 100%;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .donut-center-value {
      font-size: clamp(0.85rem, 6.5cqi, 1.2rem);
      font-weight: 700;
      color: var(--text);
      font-variant-numeric: tabular-nums;
      line-height: 1.2;
      max-width: 100%;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .donut-tooltip {
      position: absolute;
      bottom: calc(100% + 6px);
      left: 50%;
      transform: translateX(-50%);
      display: flex;
      flex-direction: column;
      gap: 2px;
      padding: 6px 8px;
      border-radius: 8px;
      background: var(--text);
      color: var(--background);
      font-size: 0.74rem;
      line-height: 1.25;
      white-space: nowrap;
      z-index: 10;
      pointer-events: none;
      box-shadow: 0 4px 12px rgba(0, 0, 0, 0.18);
    }

    .donut-list {
      list-style: none;
      margin: 0;
      padding: 0;
      width: 100%;
      min-width: 0;
      display: flex;
      flex-direction: column;
      gap: 6px;
    }

    .donut-row {
      display: grid;
      grid-template-columns: 10px 1fr auto auto;
      align-items: center;
      gap: 10px;
      padding: 6px 8px;
      border-radius: 8px;
      font-size: 0.88rem;
      color: var(--text);
      transition: background-color 0.15s ease;
    }

    .donut-row.highlighted,
    .period-list-row.highlighted {
      background: var(--border);
    }

    .donut-row--total {
      border-top: 1px solid var(--border);
      border-radius: 0;
      padding-top: 8px;
      margin-top: 2px;
      font-weight: 700;
    }

    .donut-row-main {
      display: flex;
      flex-direction: column;
      min-width: 0;
    }

    .period-list-box {
      width: 100%;
      min-width: 0;
      border: 1px solid var(--border);
      border-radius: 10px;
      overflow: hidden;
      display: flex;
      flex-direction: column;
      background: var(--surface, var(--background));
    }

    .period-list-head,
    .period-list-row,
    .period-list-foot {
      display: grid;
      grid-template-columns: 1fr auto minmax(110px, auto);
      align-items: center;
      gap: 12px;
      padding: 8px 12px;
      font-size: 0.86rem;
      color: var(--text);
    }

    .period-list-head {
      font-weight: 600;
      border-bottom: 1px solid var(--border);
      background: var(--surface, var(--background));
      opacity: 0.9;
    }

    .period-list-body {
      max-height: 260px;
      overflow-y: auto;
      scrollbar-width: thin;
      scrollbar-color: var(--border) transparent;
    }

    .period-list-body::-webkit-scrollbar {
      width: 6px;
    }

    .period-list-body::-webkit-scrollbar-thumb {
      background: var(--border);
      border-radius: 999px;
    }

    .period-list-row {
      border-bottom: 1px solid var(--border);
      transition: background-color 0.15s ease;
      cursor: pointer;
    }

    .period-list-row:last-child {
      border-bottom: 0;
    }

    .period-list-foot {
      font-weight: 700;
      border-top: 1px solid var(--border);
      background: var(--surface, var(--background));
    }

    .period-cell-name {
      display: flex;
      align-items: center;
      gap: 8px;
      min-width: 0;
    }

    .period-cell-rev {
      display: flex;
      flex-direction: row;
      align-items: baseline;
      justify-content: flex-end;
      gap: 6px;
      white-space: nowrap;
      line-height: 1.2;
    }

    .period-pct {
      font-size: 0.72rem;
      opacity: 0.75;
      font-weight: 500;
    }

    .period-list-box--comfortable .period-list-head,
    .period-list-box--comfortable .period-list-row,
    .period-list-box--comfortable .period-list-foot {
      grid-template-columns: minmax(72px, 1fr) minmax(38px, auto) minmax(96px, auto);
      gap: 10px;
      padding: 10px 12px;
    }

    .period-list-box--comfortable .period-list-body {
      max-height: 300px;
    }

    .period-list-box--comfortable .period-cell-rev {
      flex-wrap: wrap;
      row-gap: 2px;
      white-space: normal;
      text-align: right;
    }

    .num {
      text-align: right;
      font-variant-numeric: tabular-nums;
    }

    .legend-dot {
      width: 10px;
      height: 10px;
      border-radius: 50%;
      flex-shrink: 0;
    }

    .legend-dot--zero {
      border: 1px solid var(--border);
    }

    .legend-dot--empty {
      visibility: hidden;
    }

    .legend-label {
      font-weight: 600;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .legend-sub {
      font-size: 0.76rem;
      opacity: 0.75;
    }

    .legend-value,
    .legend-pct {
      font-variant-numeric: tabular-nums;
      font-weight: 600;
      white-space: nowrap;
    }

    .legend-pct {
      opacity: 0.78;
      min-width: 44px;
      text-align: right;
    }

    @media (prefers-reduced-motion: reduce) {
      .donut-slice,
      .donut-row,
      .period-list-row {
        transition: none;
      }
    }

    @media (max-width: 720px) {
      .donut-layout {
        grid-template-columns: 1fr;
        justify-items: center;
      }

      .donut-svg-wrap {
        max-width: 260px;
      }
    }

    @media print {
      .donut-tooltip {
        display: none !important;
      }

      .period-list-body {
        max-height: none !important;
        overflow: visible !important;
      }

      .period-list-box {
        border-color: #cccccc !important;
        background: #ffffff !important;
      }

      .donut-row,
      .period-list-head,
      .period-list-row,
      .period-list-foot,
      .donut-center-label,
      .donut-center-value {
        color: #111111 !important;
        background: #ffffff !important;
      }
    }
  `]
})
export class ReportChartComponent {
  @Input() items: ReportChartItem[] = [];
  @Input() emptyMessage = 'No data for this period.';
  @Input() centerLabel = 'Total';
  @Input() centerValue = '';
  @Input() centerDisplayValue: string | null = null;
  @Input() totalCount: number | null = null;
  @Input() maxSlices: number | null = null;
  @Input() showTableHeader = false;
  @Input() tableColumn1Label = 'Period';
  @Input() tableColumn2Label = 'Payments';
  @Input() tableColumn3Label = 'Revenue';
  @Input() otherLabel = 'Other periods';
  @Input() countUnit = 'payments';
  @Input() tableComfort = false;
  @Input() formatTotalFn: ((val: number) => string) | null = null;

  hoveredSlice = signal<DonutSlice | null>(null);

  get maxValue(): number {
    return this.items.reduce((max, item) => (item.value > max ? item.value : max), 0);
  }

  private get slicePlan(): { slices: DonutSlice[]; keyByLabel: Map<string, { key: string; color: string }> } {
    const positive = this.items.filter((i) => i.value > 0);
    const total = positive.reduce((sum, i) => sum + i.value, 0);
    const keyByLabel = new Map<string, { key: string; color: string }>();

    if (total <= 0) {
      return { slices: [], keyByLabel };
    }

    const limit = this.maxSlices && positive.length > this.maxSlices ? this.maxSlices : positive.length;
    const sorted = [...positive].sort((a, b) => b.value - a.value);
    const topItems = sorted.slice(0, limit);
    const restItems = sorted.slice(limit);

    const circumference = 2 * Math.PI * 56;
    const totalSlices = topItems.length + (restItems.length > 0 ? 1 : 0);
    const gap = totalSlices > 1 ? 3 : 0;
    let offset = 0;

    const slices: DonutSlice[] = topItems.map((item, idx) => {
      const color = DONUT_COLORS[idx % DONUT_COLORS.length];
      const fraction = item.value / total;
      const arcLen = fraction * circumference;
      const visibleLen = Math.max(1, arcLen - gap);
      keyByLabel.set(item.label, { key: item.label, color });

      const slice: DonutSlice = {
        key: item.label,
        label: item.label,
        formattedValue: item.formattedValue,
        percent: `${(fraction * 100).toFixed(1)}%`,
        subLabel: item.subLabel,
        color,
        dashArray: `${visibleLen} ${circumference - visibleLen}`,
        dashOffset: -offset
      };
      offset += arcLen;
      return slice;
    });

    if (restItems.length > 0) {
      const restValue = restItems.reduce((sum, i) => sum + i.value, 0);
      const restCount = restItems.reduce((sum, i) => sum + (i.count ?? 0), 0);
      const fraction = restValue / total;
      const arcLen = fraction * circumference;
      const visibleLen = Math.max(1, arcLen - gap);
      const formattedRest = this.formatTotalFn ? this.formatTotalFn(restValue) : `${restValue}`;

      for (const item of restItems) {
        keyByLabel.set(item.label, { key: this.otherLabel, color: OTHER_PERIODS_COLOR });
      }

      slices.push({
        key: this.otherLabel,
        label: this.otherLabel,
        formattedValue: formattedRest,
        percent: `${(fraction * 100).toFixed(1)}%`,
        subLabel: restCount > 0 ? `${restCount} ${this.countUnit}` : undefined,
        color: OTHER_PERIODS_COLOR,
        dashArray: `${visibleLen} ${circumference - visibleLen}`,
        dashOffset: -offset
      });
    }

    return { slices, keyByLabel };
  }

  get donutSlices(): DonutSlice[] {
    return this.slicePlan.slices;
  }

  get donutListRows(): DonutListRow[] {
    const total = this.items.reduce((sum, i) => sum + Math.max(0, i.value), 0);
    const { keyByLabel } = this.slicePlan;

    return this.items.map((item) => {
      const isZero = item.value <= 0;
      const mapping = keyByLabel.get(item.label);
      const pct = total > 0 && item.value > 0
        ? `${((item.value / total) * 100).toFixed(1)}%`
        : '0%';

      return {
        sliceKey: mapping?.key ?? null,
        label: item.label,
        count: item.count,
        subLabel: item.subLabel,
        formattedValue: item.formattedValue,
        percent: pct,
        color: isZero ? 'transparent' : (mapping?.color ?? DONUT_COLORS[0]),
        isZero
      };
    });
  }

  setHoveredSlice(slice: DonutSlice): void {
    this.hoveredSlice.set(slice);
  }

  toggleHoveredSlice(slice: DonutSlice): void {
    this.hoveredSlice.set(this.hoveredSlice()?.key === slice.key ? null : slice);
  }

  setHoveredByKey(key: string | null): void {
    if (!key) {
      this.hoveredSlice.set(null);
      return;
    }
    const match = this.donutSlices.find((s) => s.key === key) ?? null;
    this.hoveredSlice.set(match);
  }

  toggleHoveredByKey(key: string | null): void {
    if (!key) {
      return;
    }
    if (this.hoveredSlice()?.key === key) {
      this.hoveredSlice.set(null);
      return;
    }
    this.setHoveredByKey(key);
  }

  clearHoveredSlice(): void {
    this.hoveredSlice.set(null);
  }

  sliceAriaLabel(slice: DonutSlice): string {
    return slice.subLabel
      ? `${slice.label}: ${slice.formattedValue}, ${slice.subLabel}, ${slice.percent}`
      : `${slice.label}: ${slice.formattedValue}, ${slice.percent}`;
  }

  rowAriaLabel(row: DonutListRow): string {
    const countPart = row.subLabel ?? (row.count !== undefined ? `${row.count} payments` : '');
    return countPart
      ? `${row.label}: ${row.formattedValue}, ${countPart}, ${row.percent}`
      : `${row.label}: ${row.formattedValue}, ${row.percent}`;
  }
}
