import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { Subject, Subscription, of } from 'rxjs';
import { catchError, switchMap, tap } from 'rxjs/operators';

import {
  DateRangeSelection,
  ReportDateFilterComponent
} from '../shared/report-date-filter';
import { ReportChartComponent, ReportChartItem } from '../shared/report-chart';
import { ReportExportButtonComponent } from '../shared/report-export-button';
import {
  AdminDailyPassReportService,
  DailyPassReportDto
} from './admin-daily-pass-report.service';

@Component({
  selector: 'app-admin-daily-pass-report',
  standalone: true,
  imports: [
    CommonModule,
    ReportDateFilterComponent,
    ReportChartComponent,
    ReportExportButtonComponent
  ],
  styleUrls: ['../shared/report-shared.css'],
  styles: [`
    .today-badge {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      font-weight: 600;
    }

    .today-dot {
      width: 8px;
      height: 8px;
      border-radius: 50%;
      background: var(--accent, #2563eb);
      flex-shrink: 0;
    }

    .upcoming-cap-note {
      margin-top: 8px;
      font-size: 0.84rem;
      opacity: 0.8;
    }

    .upcoming-empty-row td {
      text-align: center;
      padding: 24px 12px;
      opacity: 0.78;
    }
  `],
  template: `
    <div class="report-page">
      <div class="report-header">
        <div class="report-header-text">
          <h1 class="report-title">Daily Pass Report</h1>
          <p class="report-subtitle">
            Daily pass sales in selected range (Ethiopia time, UTC+3) and today's snapshot
            @if (report(); as currentReport) {
              · {{ currentReport.fromDate }} to {{ currentReport.toDate }}
            }
          </p>
        </div>
        <app-report-export-button
          [downloading]="exporting()"
          [disabled]="loading() || !report()"
          [error]="exportError()"
          (exportCsv)="onExportCsv()"
        />
      </div>

      <app-report-date-filter
        [todayEthiopia]="report()?.todayEthiopia ?? lastTodayEthiopia()"
        [fromDate]="report()?.fromDate ?? ''"
        [toDate]="report()?.toDate ?? ''"
        (rangeChange)="onRangeChange($event)"
      />

      <p class="report-subtitle" style="margin-bottom: 14px;">
        <strong>Passes sold</strong>, <strong>Daily pass revenue</strong>, and the breakdown charts depend on the selected date range.
        <strong>Valid today</strong> and <strong>Upcoming 7 days</strong> are snapshots for today.
      </p>

      @if (loading()) {
        <div class="report-state">Loading daily pass report...</div>
      } @else if (error()) {
        <div class="report-state report-state--error" role="alert">{{ error() }}</div>
      } @else if (report(); as currentReport) {
        <div class="report-summary-grid">
          <div class="report-summary-card">
            <span class="report-summary-label">Passes sold</span>
            <span class="report-summary-value">{{ currentReport.passesSold | number }}</span>
            <span class="report-summary-meta">{{ currentReport.soldWithDiscount | number }} sold with discount</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Daily pass revenue</span>
            <span class="report-summary-value">{{ formatEtb(currentReport.totalRevenue) }}</span>
            <span class="report-summary-meta">Avg {{ formatEtb(currentReport.averagePerPass) }} per pass</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Valid today (Today)</span>
            <span class="report-summary-value">{{ currentReport.validToday | number }}</span>
            <span class="report-summary-meta">Paid passes for {{ currentReport.todayEthiopia }}</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Upcoming 7 days (Today)</span>
            <span class="report-summary-value">{{ currentReport.upcomingPasses | number }}</span>
            <span class="report-summary-meta">Paid passes scheduled next 7 days</span>
          </div>
        </div>

        <div class="report-two-col">
          <div class="report-card">
            <h2 class="report-card-title">
              Passes sold by {{ currentReport.groupBy === 'day' ? 'day' : 'month' }}
            </h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalRevenue)"
              [totalCount]="currentReport.passesSold"
              [maxSlices]="7"
              [showTableHeader]="true"
              tableColumn1Label="Period"
              tableColumn2Label="Passes"
              tableColumn3Label="Revenue"
              [formatTotalFn]="formatEtbBound"
              [items]="periodChartItems()"
              emptyMessage="No daily passes sold in this date range."
            />
          </div>

          <div class="report-card">
            <h2 class="report-card-title">By channel</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalRevenue)"
              [totalCount]="currentReport.passesSold"
              [showTableHeader]="true"
              tableColumn1Label="Channel"
              tableColumn2Label="Passes"
              tableColumn3Label="Revenue"
              [formatTotalFn]="formatEtbBound"
              [items]="channelChartItems()"
              emptyMessage="No channel data in this date range."
            />
          </div>

          <div class="report-card">
            <h2 class="report-card-title">By weekday of the pass</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalRevenue)"
              [totalCount]="currentReport.passesSold"
              [maxSlices]="7"
              [showTableHeader]="true"
              tableColumn1Label="Weekday"
              tableColumn2Label="Passes"
              tableColumn3Label="Revenue"
              [formatTotalFn]="formatEtbBound"
              [items]="weekdayChartItems()"
              emptyMessage="No daily passes sold in this date range."
            />
          </div>
        </div>

        <div class="report-card">
          <h2 class="report-card-title">Upcoming passes</h2>
          <div class="report-table-scroll">
            <table class="report-table">
              <thead>
                <tr>
                  <th>Customer</th>
                  <th>Pass date</th>
                  <th>Channel</th>
                  <th class="num">Days</th>
                </tr>
              </thead>
              <tbody>
                @if (currentReport.upcomingPassesList.length === 0) {
                  <tr class="upcoming-empty-row">
                    <td colspan="4">No daily passes for the next 7 days.</td>
                  </tr>
                } @else {
                  @for (row of currentReport.upcomingPassesList; track row.customerName + '-' + row.passDate + '-' + $index) {
                    <tr>
                      <td>{{ row.customerName }}</td>
                      <td>{{ row.passDate }}</td>
                      <td>{{ formatChannelLabel(row.channel) }}</td>
                      <td class="num">
                        @if (row.daysFromToday === 0) {
                          <span class="today-badge">
                            <span class="today-dot" aria-hidden="true"></span>
                            Today
                          </span>
                        } @else {
                          {{ row.daysFromToday }}d
                        }
                      </td>
                    </tr>
                  }
                }
              </tbody>
            </table>
          </div>
          @if (currentReport.upcomingPassesTotalCount > 200) {
            <div class="upcoming-cap-note">
              Showing 200 of {{ currentReport.upcomingPassesTotalCount | number }}
            </div>
          }
        </div>
      }
    </div>
  `
})
export class AdminDailyPassReport implements OnInit, OnDestroy {
  private readonly service = inject(AdminDailyPassReportService);
  private readonly rangeRequests$ = new Subject<DateRangeSelection>();
  private subscription: Subscription | null = null;

  readonly report = signal<DailyPassReportDto | null>(null);
  readonly loading = signal<boolean>(true);
  readonly error = signal<string | null>(null);
  readonly exporting = signal<boolean>(false);
  readonly exportError = signal<string | null>(null);
  readonly lastTodayEthiopia = signal<string>('');

  private currentSelection: DateRangeSelection = {};
  readonly formatEtbBound = (amount: number): string => this.formatEtb(amount);

  readonly periodChartItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byPeriod.map((item) => ({
      label: item.label,
      shortLabel: item.period,
      value: item.revenue,
      formattedValue: this.formatEtb(item.revenue),
      count: item.count
    }));
  });

  readonly channelChartItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byChannel.map((item) => ({
      label: this.formatChannelLabel(item.channel),
      value: item.revenue,
      formattedValue: this.formatEtb(item.revenue),
      count: item.count
    }));
  });

  readonly weekdayChartItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byWeekday.map((item) => ({
      label: item.weekday,
      shortLabel: item.weekday.slice(0, 3),
      value: item.revenue,
      formattedValue: this.formatEtb(item.revenue),
      count: item.count
    }));
  });

  ngOnInit(): void {
    this.subscription = this.rangeRequests$
      .pipe(
        tap((selection) => {
          this.currentSelection = selection;
          this.loading.set(true);
          this.error.set(null);
          this.exportError.set(null);
        }),
        switchMap((selection) =>
          this.service.getDailyPassReport(selection.fromDate, selection.toDate).pipe(
            catchError((err: unknown) => {
              this.error.set(this.extractErrorMessage(err, 'Could not load daily pass report.'));
              return of(null);
            })
          )
        )
      )
      .subscribe((data) => {
        if (data) {
          this.report.set(data);
          this.lastTodayEthiopia.set(data.todayEthiopia);
        }
        this.loading.set(false);
      });

    this.rangeRequests$.next({});
  }

  ngOnDestroy(): void {
    this.subscription?.unsubscribe();
  }

  onRangeChange(selection: DateRangeSelection): void {
    this.rangeRequests$.next(selection);
  }

  onExportCsv(): void {
    const current = this.report();
    if (!current || this.exporting()) {
      return;
    }

    this.exporting.set(true);
    this.exportError.set(null);

    this.service
      .exportDailyPassCsv(this.currentSelection.fromDate, this.currentSelection.toDate)
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.download = `dailypass_${current.fromDate}_to_${current.toDate}.csv`;
          link.click();
          URL.revokeObjectURL(url);
          this.exporting.set(false);
        },
        error: (err: unknown) => {
          this.exportError.set(this.extractErrorMessage(err, 'Could not export CSV.'));
          this.exporting.set(false);
        }
      });
  }

  formatChannelLabel(channel: string): string {
    if (channel === 'Online') {
      return 'Online (Chapa)';
    }
    return channel;
  }

  formatEtb(amount: number): string {
    return `${amount.toLocaleString('en-US', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    })} ETB`;
  }

  private extractErrorMessage(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      if (typeof err.error?.detail === 'string' && err.error.detail.trim()) {
        return err.error.detail;
      }
      if (typeof err.error === 'string' && err.error.trim()) {
        return err.error;
      }
    }
    return fallback;
  }
}
