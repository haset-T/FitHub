import { CommonModule } from '@angular/common';
import { Component, computed, signal } from '@angular/core';

import {
  DateRangeSelection,
  ReportDateFilterComponent
} from '../shared/report-date-filter';
import { ReportChartComponent, ReportChartItem } from '../shared/report-chart';
import { ReportExportButtonComponent } from '../shared/report-export-button';

export interface TrainerReportBreakdownItem {
  trainerId: number;
  trainerName: string;
  customerCount: number;
  feeTotal: number;
}

export interface TrainerReportPeriodItem {
  periodKey: string;
  label: string;
  assignmentCount: number;
}

export interface TrainerReportListItem {
  trainerId: number;
  trainerName: string;
  customerCount: number;
  status: string;
}

export interface TrainerReportData {
  todayEthiopia: string;
  fromDate: string;
  toDate: string;
  groupBy: 'day' | 'month';
  activeTrainersToday: number;
  customersWithTrainerToday: number;
  newAssignmentsInRange: number;
  trainerFeesInRange: number;
  byTrainer: TrainerReportBreakdownItem[];
  feesByTrainer: TrainerReportBreakdownItem[];
  byPeriod: TrainerReportPeriodItem[];
  trainers: TrainerReportListItem[];
}

@Component({
  selector: 'app-admin-trainer-report',
  standalone: true,
  imports: [
    CommonModule,
    ReportDateFilterComponent,
    ReportChartComponent,
    ReportExportButtonComponent
  ],
  styleUrls: ['../shared/report-shared.css'],
  styles: [`
    .trainer-empty-row td {
      text-align: center;
      padding: 24px 12px;
      opacity: 0.78;
    }
  `],
  template: `
    <div class="report-page">
      <div class="report-header">
        <div class="report-header-text">
          <h1 class="report-title">Trainer Report</h1>
          <p class="report-subtitle">
            Trainer assignments and fees in selected range (Ethiopia time, UTC+3)
            @if (activeFromDate() && activeToDate()) {
              · {{ activeFromDate() }} to {{ activeToDate() }}
            }
          </p>
        </div>
        <app-report-export-button
          [disabled]="!report()"
          disabledTooltip="Available when trainer data is connected"
        />
      </div>

      <app-report-date-filter
        [todayEthiopia]="report()?.todayEthiopia ?? ''"
        [fromDate]="activeFromDate()"
        [toDate]="activeToDate()"
        (rangeChange)="onRangeChange($event)"
      />

      @if (!report()) {
        <div class="report-note">
          Trainer data is not connected yet. This report will fill in when trainer assignments are available.
        </div>
      }

      <div class="report-summary-grid">
        <div class="report-summary-card">
          <span class="report-summary-label">Active trainers</span>
          <span class="report-summary-value">{{ activeTrainersDisplay() }}</span>
          <span class="report-summary-meta">Today</span>
        </div>

        <div class="report-summary-card">
          <span class="report-summary-label">Customers with a trainer</span>
          <span class="report-summary-value">{{ customersWithTrainerDisplay() }}</span>
          <span class="report-summary-meta">Today</span>
        </div>

        <div class="report-summary-card">
          <span class="report-summary-label">New assignments</span>
          <span class="report-summary-value">{{ newAssignmentsDisplay() }}</span>
          <span class="report-summary-meta">in range</span>
        </div>

        <div class="report-summary-card">
          <span class="report-summary-label">Trainer fees</span>
          <span class="report-summary-value">{{ trainerFeesDisplay() }}</span>
          <span class="report-summary-meta">in range</span>
        </div>
      </div>

      <div class="report-two-col">
        <div class="report-card">
          <h2 class="report-card-title">Customers per trainer</h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="customersWithTrainerDisplay()"
            [items]="customersPerTrainerItems()"
            emptyMessage="No trainer data yet."
          />
        </div>

        <div class="report-card">
          <h2 class="report-card-title">Trainer fees per trainer</h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="trainerFeesDisplay()"
            [items]="feesPerTrainerItems()"
            emptyMessage="No trainer data yet."
          />
        </div>

        <div class="report-card">
          <h2 class="report-card-title">{{ periodCardTitle() }}</h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="newAssignmentsDisplay()"
            [maxSlices]="7"
            [showTableHeader]="true"
            [items]="assignmentsByPeriodItems()"
            emptyMessage="No trainer data yet."
          />
        </div>
      </div>

      <div class="report-card">
        <h2 class="report-card-title">Trainers and their customers</h2>
        <div class="report-table-scroll">
          <table class="report-table">
            <thead>
              <tr>
                <th>Trainer</th>
                <th class="num">Customers</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @if (trainerRows().length === 0) {
                <tr class="trainer-empty-row">
                  <td colspan="3">No trainer data yet.</td>
                </tr>
              } @else {
                @for (trainer of trainerRows(); track trainer.trainerId) {
                  <tr>
                    <td>{{ trainer.trainerName }}</td>
                    <td class="num">{{ trainer.customerCount | number }}</td>
                    <td>{{ trainer.status }}</td>
                  </tr>
                }
              }
            </tbody>
          </table>
        </div>
      </div>
    </div>
  `
})
export class AdminTrainerReport {
  readonly report = signal<TrainerReportData | null>(null);
  private readonly selectedFromDate = signal<string>('');
  private readonly selectedToDate = signal<string>('');

  readonly activeFromDate = computed(() => this.report()?.fromDate ?? this.selectedFromDate());
  readonly activeToDate = computed(() => this.report()?.toDate ?? this.selectedToDate());

  readonly activeTrainersDisplay = computed(() => {
    const data = this.report();
    return data ? data.activeTrainersToday.toLocaleString('en-US') : '-';
  });

  readonly customersWithTrainerDisplay = computed(() => {
    const data = this.report();
    return data ? data.customersWithTrainerToday.toLocaleString('en-US') : '-';
  });

  readonly newAssignmentsDisplay = computed(() => {
    const data = this.report();
    return data ? data.newAssignmentsInRange.toLocaleString('en-US') : '-';
  });

  readonly trainerFeesDisplay = computed(() => {
    const data = this.report();
    return data ? this.formatEtb(data.trainerFeesInRange) : '-';
  });

  readonly periodCardTitle = computed(() => {
    const data = this.report();
    if (!data) {
      return 'New assignments by day/month';
    }
    return data.groupBy === 'day' ? 'New assignments by day' : 'New assignments by month';
  });

  readonly customersPerTrainerItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byTrainer.map((item) => ({
      label: item.trainerName,
      value: item.customerCount,
      formattedValue: item.customerCount.toLocaleString('en-US'),
      count: item.customerCount
    }));
  });

  readonly feesPerTrainerItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.feesByTrainer.map((item) => ({
      label: item.trainerName,
      value: item.feeTotal,
      formattedValue: this.formatEtb(item.feeTotal),
      count: item.customerCount
    }));
  });

  readonly assignmentsByPeriodItems = computed<ReportChartItem[]>(() => {
    const data = this.report();
    if (!data) {
      return [];
    }
    return data.byPeriod.map((item) => ({
      label: item.label,
      shortLabel: item.periodKey,
      value: item.assignmentCount,
      formattedValue: item.assignmentCount.toLocaleString('en-US'),
      count: item.assignmentCount
    }));
  });

  readonly trainerRows = computed<TrainerReportListItem[]>(() => {
    return this.report()?.trainers ?? [];
  });

  onRangeChange(selection: DateRangeSelection): void {
    this.selectedFromDate.set(selection.fromDate ?? '');
    this.selectedToDate.set(selection.toDate ?? '');
  }

  private formatEtb(amount: number): string {
    return `${amount.toLocaleString('en-US', {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2
    })} ETB`;
  }
}
