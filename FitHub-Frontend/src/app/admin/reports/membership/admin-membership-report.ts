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
  AdminMembershipReportService,
  MembershipReportDto
} from './admin-membership-report.service';

@Component({
  selector: 'app-admin-membership-report',
  standalone: true,
  imports: [
    CommonModule,
    ReportDateFilterComponent,
    ReportChartComponent,
    ReportExportButtonComponent
  ],
  styleUrls: ['../shared/report-shared.css'],
  styles: [`
    .expiring-badge {
      display: inline-flex;
      align-items: center;
      gap: 6px;
      font-weight: 600;
    }

    .expiring-dot {
      width: 8px;
      height: 8px;
      border-radius: 50%;
      background: var(--border);
      flex-shrink: 0;
    }

    .expiring-dot--urgent {
      background: var(--danger, #c62828);
    }

    .expiring-cap-note {
      margin-top: 8px;
      font-size: 0.84rem;
      opacity: 0.8;
    }
  `],
  template: `
    <div class="report-page">
      <div class="report-header">
        <div class="report-header-text">
          <h1 class="report-title">Membership Report</h1>
          <p class="report-subtitle">
            Sales in selected range (Ethiopia time, UTC+3) and today's active snapshot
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
        <strong>New memberships</strong> and <strong>Sold with discount</strong> depend on the selected date range.
        <strong>Active today</strong>, <strong>Expiring in 7 days</strong>, and <strong>Expiring soon</strong> are snapshots for today.
      </p>

      @if (loading()) {
        <div class="report-state">Loading membership report...</div>
      } @else if (error()) {
        <div class="report-state report-state--error" role="alert">{{ error() }}</div>
      } @else if (report(); as currentReport) {
        <div class="report-summary-grid">
          <div class="report-summary-card">
            <span class="report-summary-label">New memberships</span>
            <span class="report-summary-value">{{ currentReport.newSold | number }}</span>
            <span class="report-summary-meta">{{ formatEtb(currentReport.totalRevenue) }} total</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Active today (Today)</span>
            <span class="report-summary-value">{{ currentReport.activeNow | number }}</span>
            <span class="report-summary-meta">{{ currentReport.scheduledCount | number }} start later</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Expiring in 7 days (Today)</span>
            <span class="report-summary-value">{{ currentReport.expiringIn7Days | number }}</span>
            <span class="report-summary-meta">Active memberships ending soon</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Sold with discount</span>
            <span class="report-summary-value">{{ currentReport.soldWithDiscount | number }}</span>
            <span class="report-summary-meta">In selected date range</span>
          </div>
        </div>

        <div class="report-card">
          <h2 class="report-card-title">
            New memberships by {{ currentReport.groupBy === 'day' ? 'day' : 'month' }}
          </h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="formatEtb(currentReport.totalRevenue)"
            [totalCount]="currentReport.newSold"
            [maxSlices]="7"
            [showTableHeader]="true"
            tableColumn1Label="Period"
            tableColumn2Label="Memberships"
            tableColumn3Label="Revenue"
            countUnit="memberships"
            [formatTotalFn]="formatEtbBound"
            [items]="periodChartItems()"
            emptyMessage="No memberships sold in this date range."
          />
        </div>

        <div class="report-two-col">
          <div class="report-card">
            <h2 class="report-card-title">By package</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalRevenue)"
              [items]="packageChartItems()"
              emptyMessage="No package sales in this range."
            />
          </div>

          <div class="report-card">
            <h2 class="report-card-title">By channel</h2>
            <app-report-chart
              centerLabel="Total"
              [centerValue]="formatEtb(currentReport.totalRevenue)"
              [items]="channelChartItems()"
              emptyMessage="No channel data in this range."
            />
          </div>
        </div>

        <div class="report-card">
          <h2 class="report-card-title">Expiring soon (Today · next 30 days)</h2>
          @if (currentReport.expiringSoon.length === 0) {
            <div class="report-state" style="margin-bottom: 0;">
              No memberships expire in the next 30 days.
            </div>
          } @else {
            <div class="report-table-scroll">
              <table class="report-table">
                <thead>
                  <tr>
                    <th>Customer</th>
                    <th>Package</th>
                    <th>Ends</th>
                    <th class="num">Days left</th>
                  </tr>
                </thead>
                <tbody>
                  @for (row of currentReport.expiringSoon; track $index) {
                    <tr>
                      <td>{{ row.customerName }}</td>
                      <td>{{ row.packageName }}</td>
                      <td>{{ row.endDate }}</td>
                      <td class="num">
                        <span class="expiring-badge">
                          <span
                            class="expiring-dot"
                            [class.expiring-dot--urgent]="row.daysLeft <= 7"
                            aria-hidden="true"
                          ></span>
                          <span>{{ row.daysLeft === 0 ? 'Ends today' : row.daysLeft + ' days' }}</span>
                        </span>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
            @if (currentReport.expiringSoonTotalCount > currentReport.expiringSoon.length) {
              <div class="expiring-cap-note">
                Showing {{ currentReport.expiringSoon.length }} of {{ currentReport.expiringSoonTotalCount | number }}
              </div>
            }
          }
        </div>
      }
    </div>
  `
})
export class AdminMembershipReport implements OnInit, OnDestroy {
  private service = inject(AdminMembershipReportService);
  private rangeRequests$ = new Subject<DateRangeSelection>();
  private sub = new Subscription();

  report = signal<MembershipReportDto | null>(null);
  lastTodayEthiopia = signal<string | null>(null);
  loading = signal(true);
  error = signal<string | null>(null);

  exporting = signal(false);
  exportError = signal<string | null>(null);

  periodChartItems = signal<ReportChartItem[]>([]);
  packageChartItems = signal<ReportChartItem[]>([]);
  channelChartItems = signal<ReportChartItem[]>([]);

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
            this.service.getMembershipReport(range.fromDate, range.toDate).pipe(
              catchError((err: HttpErrorResponse) => {
                this.loading.set(false);
                this.error.set(
                  err?.error?.detail ||
                  err?.error?.title ||
                  'Could not load the membership report. Please try again.'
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

    this.service.exportMembershipCsv(fromDate, toDate).subscribe({
      next: (blob) => {
        this.exporting.set(false);
        const url = URL.createObjectURL(blob);
        const link = document.createElement('a');
        link.href = url;
        link.download = `membership_${fromDate}_to_${toDate}.csv`;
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

  private buildChartItems(data: MembershipReportDto): void {
    this.periodChartItems.set(data.byPeriod.map((p) => ({
      label: p.label,
      value: p.revenue,
      formattedValue: this.formatEtb(p.revenue),
      count: p.count,
      subLabel: `${p.count} ${p.count === 1 ? 'membership' : 'memberships'}`
    })));

    this.packageChartItems.set(data.byPackage.map((p) => ({
      label: p.packageName,
      value: p.revenue,
      formattedValue: this.formatEtb(p.revenue),
      count: p.count,
      subLabel: `${p.count} ${p.count === 1 ? 'membership' : 'memberships'}`
    })));

    this.channelChartItems.set(data.byChannel.map((c) => ({
      label: this.formatChannelLabel(c.channel),
      value: c.revenue,
      formattedValue: this.formatEtb(c.revenue),
      count: c.count,
      subLabel: `${c.count} ${c.count === 1 ? 'membership' : 'memberships'}`
    })));
  }

  private formatChannelLabel(channel: string): string {
    switch (channel) {
      case 'Online':
        return 'Online (Chapa)';
      default:
        return channel;
    }
  }
}
