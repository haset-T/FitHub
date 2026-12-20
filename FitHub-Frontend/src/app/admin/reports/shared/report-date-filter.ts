import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, OnChanges, Output, SimpleChanges } from '@angular/core';
import { FormsModule } from '@angular/forms';

export type QuickRangeKey =
  | 'this-week'
  | 'this-month'
  | 'last-3-months'
  | 'last-6-months'
  | 'this-year'
  | 'custom';

export interface DateRangeSelection {
  fromDate?: string;
  toDate?: string;
}

@Component({
  selector: 'app-report-date-filter',
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
    <div class="date-filter no-print">
      <div class="quick-buttons" role="group" aria-label="Date range presets">
        @for (btn of quickButtons; track btn.key) {
          <button
            type="button"
            class="quick-btn"
            [class.active]="activePreset === btn.key"
            (click)="selectPreset(btn.key)"
          >
            {{ btn.label }}
          </button>
        }
      </div>

      @if (activePreset === 'custom') {
        <div class="custom-range">
          <label class="date-field">
            <span>From</span>
            <input type="date" [(ngModel)]="customFrom" />
          </label>
          <label class="date-field">
            <span>To</span>
            <input type="date" [(ngModel)]="customTo" />
          </label>
          <button type="button" class="apply-btn" (click)="applyCustom()">Apply</button>
        </div>
        @if (validationError) {
          <div class="filter-error" role="alert">{{ validationError }}</div>
        }
      }

      @if (fromDate && toDate) {
        <div class="chosen-range">
          Showing: <strong>{{ fromDate }}</strong> to <strong>{{ toDate }}</strong>
        </div>
      }
    </div>
  `,
  styles: [`
    .date-filter {
      display: flex;
      flex-direction: column;
      gap: 10px;
      margin-bottom: 16px;
    }

    .quick-buttons {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
    }

    .quick-btn,
    .apply-btn {
      padding: 7px 12px;
      border-radius: 10px;
      border: 1px solid var(--border);
      background: var(--surface, var(--background));
      color: var(--text);
      font-size: 0.88rem;
      font-weight: 600;
      cursor: pointer;
    }

    .quick-btn.active,
    .apply-btn {
      background: var(--accent);
      border-color: var(--accent);
      color: var(--background);
    }

    .custom-range {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-end;
      gap: 10px;
    }

    .date-field {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.82rem;
      font-weight: 600;
      color: var(--text);
    }

    .date-field input[type='date'] {
      padding: 6px 10px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: var(--surface, var(--background));
      color: var(--text);
      font-size: 0.88rem;
    }

    .filter-error {
      color: var(--danger, #c62828);
      font-size: 0.86rem;
      font-weight: 600;
    }

    .chosen-range {
      font-size: 0.86rem;
      color: var(--text);
      opacity: 0.85;
    }
  `]
})
export class ReportDateFilterComponent implements OnChanges {
  @Input() todayEthiopia: string | null = null;
  @Input() fromDate = '';
  @Input() toDate = '';
  @Input() initialPreset: QuickRangeKey | '' = 'this-month';
  @Output() rangeChange = new EventEmitter<DateRangeSelection>();

  activePreset: QuickRangeKey | '' = 'this-month';
  customFrom = '';
  customTo = '';
  validationError: string | null = null;

  readonly quickButtons: { key: QuickRangeKey; label: string }[] = [
    { key: 'this-week', label: 'This week' },
    { key: 'this-month', label: 'This month' },
    { key: 'last-3-months', label: 'Last 3 months' },
    { key: 'last-6-months', label: 'Last 6 months' },
    { key: 'this-year', label: 'This year' },
    { key: 'custom', label: 'Custom' }
  ];

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['initialPreset'] && changes['initialPreset'].firstChange) {
      this.activePreset = this.initialPreset;
    }
    if ((changes['fromDate'] || changes['toDate']) && this.activePreset !== 'custom') {
      this.customFrom = this.fromDate;
      this.customTo = this.toDate;
    }
  }

  selectPreset(preset: QuickRangeKey): void {
    this.activePreset = preset;
    this.validationError = null;

    if (preset === 'custom') {
      this.customFrom = this.fromDate;
      this.customTo = this.toDate;
      return;
    }

    if (preset === 'this-month' && !this.todayEthiopia) {
      this.rangeChange.emit({});
      return;
    }

    const today = this.todayEthiopia;
    if (!today) {
      this.rangeChange.emit({});
      return;
    }

    const range = this.computePresetRange(preset, today);
    this.rangeChange.emit(range);
  }

  applyCustom(): void {
    this.validationError = null;

    if (!this.customFrom || !this.customTo) {
      this.validationError = 'Please choose both start and end dates.';
      return;
    }

    const fromMs = this.parseUtcDate(this.customFrom);
    const toMs = this.parseUtcDate(this.customTo);

    if (fromMs === null || toMs === null) {
      this.validationError = 'Please enter valid dates.';
      return;
    }

    if (fromMs > toMs) {
      this.validationError = 'The start date must be before the end date.';
      return;
    }

    const days = Math.floor((toMs - fromMs) / 86_400_000) + 1;
    if (days > 366) {
      this.validationError = 'Please choose a range of at most 366 days.';
      return;
    }

    this.rangeChange.emit({ fromDate: this.customFrom, toDate: this.customTo });
  }

  private computePresetRange(preset: Exclude<QuickRangeKey, 'custom'>, todayStr: string): DateRangeSelection {
    const [y, m, d] = todayStr.split('-').map(Number);

    switch (preset) {
      case 'this-week': {
        const utc = new Date(Date.UTC(y, m - 1, d));
        const dayOfWeek = utc.getUTCDay(); // 0=Sun, 1=Mon, ...
        const daysSinceMonday = dayOfWeek === 0 ? 6 : dayOfWeek - 1;
        const monday = new Date(Date.UTC(y, m - 1, d - daysSinceMonday));
        return { fromDate: this.formatUtcDate(monday), toDate: todayStr };
      }
      case 'this-month': {
        const first = new Date(Date.UTC(y, m - 1, 1));
        return { fromDate: this.formatUtcDate(first), toDate: todayStr };
      }
      case 'last-3-months':
        return { fromDate: this.subtractMonthsClamped(y, m, d, 3), toDate: todayStr };
      case 'last-6-months':
        return { fromDate: this.subtractMonthsClamped(y, m, d, 6), toDate: todayStr };
      case 'this-year': {
        const jan1 = new Date(Date.UTC(y, 0, 1));
        return { fromDate: this.formatUtcDate(jan1), toDate: todayStr };
      }
    }
  }

  private subtractMonthsClamped(year: number, month: number, day: number, months: number): string {
    const totalMonths = year * 12 + (month - 1) - months;
    const targetYear = Math.floor(totalMonths / 12);
    const targetMonthIndex = ((totalMonths % 12) + 12) % 12; // 0..11
    const lastDayOfTargetMonth = new Date(Date.UTC(targetYear, targetMonthIndex + 1, 0)).getUTCDate();
    const clampedDay = Math.min(day, lastDayOfTargetMonth);
    return this.formatUtcDate(new Date(Date.UTC(targetYear, targetMonthIndex, clampedDay)));
  }

  private parseUtcDate(value: string): number | null {
    const parts = value.split('-').map(Number);
    if (parts.length !== 3 || parts.some(Number.isNaN)) {
      return null;
    }
    return Date.UTC(parts[0], parts[1] - 1, parts[2]);
  }

  private formatUtcDate(date: Date): string {
    const y = date.getUTCFullYear();
    const m = String(date.getUTCMonth() + 1).padStart(2, '0');
    const d = String(date.getUTCDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }
}
