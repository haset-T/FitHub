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
  AdminDiscountReportService,
  DiscountReportDto
} from './admin-discount-report.service';

@Component({
  selector: 'app-admin-discount-report',
  standalone: true,
  imports: [
    CommonModule,
    ReportDateFilterComponent,
    ReportChartComponent,
    ReportExportButtonComponent
  ],
  styleUrls: ['../shared/report-shared.css'],
  styles: [`
    .status-pill {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      padding: 2px 8px;
      border-radius: 999px;
      border: 1px solid var(--border);
      font-size: 0.78rem;
      font-weight: 600;
      white-space: nowrap;
    }

    .status-dot {
      width: 7px;
      height: 7px;
      border-radius: 50%;
      background: var(--border);
      flex-shrink: 0;
    }

    .status-pill--running .status-dot {
      background: #10b981;
    }

    .status-pill--upcoming .status-dot {
      background: var(--accent, #2563eb);
    }

    .status-pill--ended .status-dot {
      background: #94a3b8;
    }

    .offers-cap-note {
      margin-top: 8px;
      font-size: 0.84rem;
      opacity: 0.8;
    }

    .offers-empty-row td {
      text-align: center;
      padding: 24px 12px;
      opacity: 0.78;
    }

    .offers-table th:first-child,
    .offers-table td:first-child {
      min-width: 180px;
    }

    .offers-table th,
    .offers-table td {
      padding: 10px 12px;
    }

    @media (max-width: 720px) {
      .offers-table th:first-child,
      .offers-table td:first-child {
        min-width: 0;
      }

      .offers-table thead {
        display: none;
      }

      .offers-table tbody tr {
        display: flex;
        flex-direction: column;
        gap: 6px;
        padding: 12px;
        border-bottom: 1px solid var(--border);
      }

      .offers-table tbody td {
        display: flex;
        justify-content: space-between;
        align-items: center;
        gap: 8px;
        padding: 0;
        border-bottom: 0;
        text-align: right;
      }

      .offers-table tbody td::before {
        content: attr(data-label);
        font-weight: 600;
        opacity: 0.78;
        text-align: left;
      }

      .offers-table tbody tr.offers-empty-row td {
        display: block;
        text-align: center;
        padding: 20px 12px;
      }

      .offers-table tbody tr.offers-empty-row td::before {
        content: none;
      }
    }
  `],
  template: `
    <div class="report-page">
      <div class="report-header">
        <div class="report-header-text">
          <h1 class="report-title">Discount Usage Report</h1>
          <p class="report-subtitle">
            Discounted sales in selected range (Ethiopia time, UTC+3) and today's offer status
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
        <strong>Discount given</strong>, <strong>Discounted items</strong>, <strong>Average discount</strong>, and the breakdown charts depend on the selected date range.
        <strong>Running offers</strong> and offer statuses are snapshots for today.
      </p>

      @if (loading()) {
        <div class="report-state">Loading discount usage report...</div>
      } @else if (error()) {
        <div class="report-state report-state--error" role="alert">{{ error() }}</div>
      } @else if (report(); as currentReport) {
        <div class="report-summary-grid">
          <div class="report-summary-card">
            <span class="report-summary-label">Discount given</span>
            <span class="report-summary-value">{{ formatEtb(currentReport.totalDiscountGiven) }}</span>
            <span class="report-summary-meta">{{ formatEtb(currentReport.revenueFromDiscounted) }} revenue from discounted items</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Discounted items</span>
            <span class="report-summary-value">{{ currentReport.discountedItems | number }}</span>
            <span class="report-summary-meta">Across {{ currentReport.paymentsWithDiscount | number }} payments</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Average discount</span>
            <span class="report-summary-value">{{ currentReport.averageDiscountPercent | number:'1.0-2' }}%</span>
            <span class="report-summary-meta">{{ currentReport.discountShareOfRevenue | number:'1.0-2' }}% share of gross</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Running offers (Today)</span>
            <span class="report-summary-value">{{ currentReport.runningOffers | number }}</span>
            <span class="report-summary-meta">{{ currentReport.upcomingOffers | number }} upcoming</span>
          </div>
        </div>

        <div class="report-card">
          <h2 class="report-card-title">
            Discount given by {{ currentReport.groupBy === 'day' ? 'day' : 'month' }}
          </h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="formatEtb(currentReport.totalDiscountGiven)"
            [totalCount]="currentReport.discountedItems"
            [maxSlices]="7"
            [showTableHeader]="true"
            [tableComfort]="true"
            tableColumn1Label="Period"
            tableColumn2Label="Items"
            tableColumn3Label="Discount"
            countUnit="items"
            [formatTotalFn]="formatEtbBound"
            [items]="periodChartItems()"
            emptyMessage="No discounted sales in this date range."
          />
        </div>

        <div class="report-two-col">
          <div class="report-card">
            <h2 class="report-card-title">By offer</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalDiscountGiven)"
              [totalCount]="currentReport.discountedItems"
              [maxSlices]="7"
              [showTableHeader]="true"
              [tableComfort]="true"
              tableColumn1Label="Offer"
              tableColumn2Label="Items"
              tableColumn3Label="Discount"
              countUnit="items"
              [formatTotalFn]="formatEtbBound"
              [items]="offerChartItems()"
              emptyMessage="No discounted sales in this date range."
            />
          </div>

          <div class="report-card">
            <h2 class="report-card-title">By channel</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalDiscountGiven)"
              [totalCount]="currentReport.discountedItems"
              [showTableHeader]="true"
              [tableComfort]="true"
              tableColumn1Label="Channel"
              tableColumn2Label="Items"
              tableColumn3Label="Discount"
              countUnit="items"
              [formatTotalFn]="formatEtbBound"
              [items]="channelChartItems()"
              emptyMessage="No discounted sales in this date range."
            />
          </div>
        </div>

        <div class="report-card">
          <h2 class="report-card-title">By item type</h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="formatEtb(currentReport.totalDiscountGiven)"
            [totalCount]="currentReport.discountedItems"
            [showTableHeader]="true"
            [tableComfort]="true"
            tableColumn1Label="Item type"
            tableColumn2Label="Items"
            tableColumn3Label="Discount"
            countUnit="items"
            [formatTotalFn]="formatEtbBound"
            [items]="itemTypeChartItems()"
            emptyMessage="No discounted sales in this date range."
          />
        </div>

        <div class="report-card">
          <h2 class="report-card-title">Offers</h2>
          <div class="report-table-scroll">
            <table class="report-table offers-table">
              <thead>
                <tr>
                  <th>Offer</th>
                  <th>Package</th>
                  <th>Period</th>
                  <th>Status</th>
                  <th class="num">Used</th>
                  <th class="num">Discount given</th>
                </tr>
              </thead>
              <tbody>
                @if (currentReport.offersList.length === 0) {
                  <tr class="offers-empty-row">
                    <td colspan="6">No discount offers yet.</td>
                  </tr>
                } @else {
                  @for (offer of currentReport.offersList; track offer.id) {
                    <tr>
                      <td data-label="Offer">{{ offer.name }}</td>
                      <td data-label="Package">{{ offer.packageName }}</td>
                      <td data-label="Period">{{ offer.startDate }} to {{ offer.endDate }}</td>
                      <td data-label="Status">
                        <span
                          class="status-pill"
                          [class.status-pill--running]="offer.status === 'Running'"
                          [class.status-pill--upcoming]="offer.status === 'Upcoming'"
                          [class.status-pill--ended]="offer.status === 'Ended'"
                        >
                          <span class="status-dot" aria-hidden="true"></span>
                          {{ offer.status }}
                        </span>
                      </td>
                      <td data-label="Used" class="num">{{ offer.itemsInRange | number }}</td>
                      <td data-label="Discount given" class="num">{{ formatEtb(offer.discountGivenInRange) }}</td>
                    </tr>
                  }
                }
              </tbody>
            </table>
          </div>
          @if (currentReport.offersTotalCount > 200) {
            <div class="offers-cap-note">
              Showing 200 of {{ currentReport.offersTotalCount | number }}
            </div>
          }
        </div>
      }
    </div>
  `
})
export class AdminDiscountReport implements OnInit, OnDestroy {
  private readonly service = inject(AdminDiscountReportService);
  private readonly rangeRequests$ = new Subject<DateRangeSelection>();
  private subscription: Subscription | null = null;

  readonly report = signal<DiscountReportDto | null>(null);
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
      value: item.discountGiven,
      formattedValue: this.formatEtb(item.discountGiven),
      count: item.items
    }));
  });

  readonly offerChartItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byOffer.map((item) => ({
      label: item.offerName,
      value: item.discountGiven,
      formattedValue: this.formatEtb(item.discountGiven),
      count: item.items
    }));
  });

  readonly channelChartItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byChannel.map((item) => ({
      label: this.formatChannelLabel(item.channel),
      value: item.discountGiven,
      formattedValue: this.formatEtb(item.discountGiven),
      count: item.items
    }));
  });

  readonly itemTypeChartItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byItemType.map((item) => ({
      label: item.itemType === 'DailyPass' ? 'Daily pass' : item.itemType,
      value: item.discountGiven,
      formattedValue: this.formatEtb(item.discountGiven),
      count: item.items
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
          this.service.getDiscountReport(selection.fromDate, selection.toDate).pipe(
            catchError((err: unknown) => {
              this.error.set(this.extractErrorMessage(err, 'Could not load discount usage report.'));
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
      .exportDiscountCsv(this.currentSelection.fromDate, this.currentSelection.toDate)
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.download = `discounts_${current.fromDate}_to_${current.toDate}.csv`;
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
