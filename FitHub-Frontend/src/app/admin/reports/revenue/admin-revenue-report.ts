import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { Subject, Subscription, of } from 'rxjs';
import { catchError, switchMap, tap } from 'rxjs/operators';

import {
  DateRangeSelection,
  ReportDateFilterComponent
} from '../shared/report-date-filter';
import { ReportChartComponent, ReportChartItem } from '../shared/report-chart';
import { ReportExportButtonComponent } from '../shared/report-export-button';
import {
  AdminRevenueReportService,
  RevenueReportDto
} from './admin-revenue-report.service';

@Component({
  selector: 'app-admin-revenue-report',
  standalone: true,
  imports: [
    CommonModule,
    ReportDateFilterComponent,
    ReportChartComponent,
    ReportExportButtonComponent
  ],
  styleUrls: ['../shared/report-shared.css'],
  template: `
    <div class="report-page">
      <div class="report-header">
        <div class="report-header-text">
          <h1 class="report-title">Revenue Report</h1>
          <p class="report-subtitle">
            Paid revenue in Ethiopia time (UTC+3)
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

      @if (loading()) {
        <div class="report-state">Loading revenue report...</div>
      } @else if (error()) {
        <div class="report-state report-state--error" role="alert">{{ error() }}</div>
      } @else if (report(); as currentReport) {
        <div class="report-summary-grid">
          <div class="report-summary-card">
            <span class="report-summary-label">Total revenue</span>
            <span class="report-summary-value">{{ formatEtb(currentReport.totalRevenue) }}</span>
            <span class="report-summary-meta">Status: Paid only</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Payments</span>
            <span class="report-summary-value">{{ currentReport.paidCount | number }}</span>
            <span class="report-summary-meta">Completed payments</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Average payment</span>
            <span class="report-summary-value">{{ formatEtb(currentReport.averagePayment) }}</span>
            <span class="report-summary-meta">Per paid payment</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Discounts given</span>
            <span class="report-summary-value">{{ formatEtb(currentReport.discountsGiven.amount) }}</span>
            <span class="report-summary-meta">
              Across {{ currentReport.discountsGiven.itemCount | number }} discounted items
            </span>
          </div>
        </div>

        @if (currentReport.needsReview.count > 0) {
          <div class="report-note">
            {{ currentReport.needsReview.count }}
            {{ currentReport.needsReview.count === 1 ? 'payment needs' : 'payments need' }}
            review ({{ formatEtb(currentReport.needsReview.amount) }}, excluded from total revenue).
          </div>
        }

        <div class="report-card">
          <h2 class="report-card-title">
            Revenue by {{ currentReport.groupBy === 'day' ? 'day' : 'month' }}
          </h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="formatEtb(currentReport.totalRevenue)"
            [totalCount]="currentReport.paidCount"
            [maxSlices]="7"
            [showTableHeader]="true"
            [formatTotalFn]="formatEtbBound"
            [items]="periodChartItems()"
            emptyMessage="No paid revenue in this date range."
          />
        </div>

        <div class="report-two-col">
          <div class="report-card">
            <h2 class="report-card-title">Revenue by method</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalRevenue)"
              [items]="methodChartItems()"
              emptyMessage="No payment method data in this range."
            />
          </div>

          <div class="report-card">
            <h2 class="report-card-title">Revenue by item type</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalRevenue)"
              [items]="itemTypeChartItems()"
              emptyMessage="No item type data in this range."
            />
          </div>
        </div>
      }
    </div>
  `
})
export class AdminRevenueReport implements OnInit, OnDestroy {
  private service = inject(AdminRevenueReportService);
  private rangeRequests$ = new Subject<DateRangeSelection>();
  private sub = new Subscription();

  report = signal<RevenueReportDto | null>(null);
  lastTodayEthiopia = signal<string | null>(null);
  loading = signal(true);
  error = signal<string | null>(null);

  exporting = signal(false);
  exportError = signal<string | null>(null);

  periodChartItems = signal<ReportChartItem[]>([]);
  methodChartItems = signal<ReportChartItem[]>([]);
  itemTypeChartItems = signal<ReportChartItem[]>([]);

  ngOnInit(): void {
    this.sub.add(
      this.rangeRequests$
        .pipe(
          tap(() => {
            this.loading.set(true);
            this.error.set(null);
            this.report.set(null);
          }),
          switchMap((range) =>
            this.service.getRevenue(range.fromDate, range.toDate).pipe(
              catchError((err: HttpErrorResponse) => {
                this.loading.set(false);
                this.error.set(
                  err?.error?.detail ||
                  err?.error?.title ||
                  'Could not load the revenue report. Please try again.'
                );
                return of(null);
              })
            )
          )
        )
        .subscribe((data) => {
          this.loading.set(false);
          if (!data) {
            return;
          }
          this.report.set(data);
          this.lastTodayEthiopia.set(data.todayEthiopia);
          this.buildChartItems(data);
        })
    );

    this.rangeRequests$.next({});
  }

  ngOnDestroy(): void {
    this.sub.unsubscribe();
  }

  onRangeChange(range: DateRangeSelection): void {
    this.rangeRequests$.next(range);
  }

  onExportCsv(): void {
    const currentReport = this.report();
    if (!currentReport || this.exporting()) {
      return;
    }

    this.exporting.set(true);
    this.exportError.set(null);
    const { fromDate, toDate } = currentReport;

    this.service.exportRevenueCsv(fromDate, toDate).subscribe({
      next: (blob) => {
        this.exporting.set(false);
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = `revenue_${fromDate}_to_${toDate}.csv`;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: () => {
        this.exporting.set(false);
        this.exportError.set('Could not download CSV. Please try again.');
      }
    });
  }

  formatEtbBound = (amount: number): string => this.formatEtb(amount);

  formatEtb(amount: number): string {
    const formatted = new Intl.NumberFormat('en-US', {
      minimumFractionDigits: 0,
      maximumFractionDigits: 2
    }).format(amount);
    return `${formatted} ETB`;
  }

  private buildChartItems(data: RevenueReportDto): void {
    this.periodChartItems.set(data.byPeriod.map((p) => ({
      label: p.label,
      value: p.revenue,
      formattedValue: this.formatEtb(p.revenue),
      count: p.count,
      subLabel: `${p.count} ${p.count === 1 ? 'payment' : 'payments'}`
    })));

    this.methodChartItems.set(data.byMethod.map((m) => ({
      label: this.formatMethodLabel(m.method),
      value: m.revenue,
      formattedValue: this.formatEtb(m.revenue),
      subLabel: `${m.count} ${m.count === 1 ? 'payment' : 'payments'}`
    })));

    this.itemTypeChartItems.set(data.byItemType.map((t) => ({
      label: this.formatItemTypeLabel(t.itemType),
      value: t.revenue,
      formattedValue: this.formatEtb(t.revenue),
      subLabel: `${t.count} ${t.countType === 'lineItems' ? 'line items' : 'payments'}`
    })));
  }

  private formatMethodLabel(method: string): string {
    switch (method) {
      case 'BankTransfer':
        return 'Bank transfer';
      case 'Chapa':
        return 'Online (Chapa)';
      default:
        return method;
    }
  }

  private formatItemTypeLabel(itemType: string): string {
    switch (itemType) {
      case 'DailyPass':
        return 'Daily pass';
      default:
        return itemType;
    }
  }
}
