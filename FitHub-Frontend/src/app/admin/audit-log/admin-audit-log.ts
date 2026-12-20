import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Subject, Subscription, of } from 'rxjs';
import { catchError, debounceTime, distinctUntilChanged, switchMap, tap } from 'rxjs/operators';

import { ReportChartComponent, ReportChartItem } from '../reports/shared/report-chart';
import {
  DateRangeSelection,
  ReportDateFilterComponent
} from '../reports/shared/report-date-filter';
import { ReportExportButtonComponent } from '../reports/shared/report-export-button';
import {
  AdminAuditLogQueryParams,
  AdminAuditLogResponseDto,
  AdminAuditLogService
} from './admin-audit-log.service';

@Component({
  selector: 'app-admin-audit-log',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReportDateFilterComponent,
    ReportChartComponent,
    ReportExportButtonComponent
  ],
  styleUrls: ['../reports/shared/report-shared.css'],
  styles: [`
    .report-page,
    .report-card {
      min-width: 0;
    }

    .audit-action-list {
      width: 100%;
      min-width: 0;
      border: 1px solid var(--border);
      border-radius: 10px;
      overflow: hidden;
    }

    .audit-action-table {
      width: 100%;
      border-collapse: collapse;
      font-size: 0.9rem;
    }

    .audit-action-table th,
    .audit-action-table td {
      padding: 9px 12px;
      border-bottom: 1px solid var(--border);
      text-align: left;
    }

    .audit-action-table tbody tr:last-child td {
      border-bottom: 0;
    }

    .audit-action-table th.num,
    .audit-action-table td.num {
      text-align: right;
      font-variant-numeric: tabular-nums;
      white-space: nowrap;
    }

    .audit-action-table tfoot td {
      font-weight: 700;
      border-top: 1px solid var(--border);
      border-bottom: 0;
    }

    .audit-filters-row {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-end;
      gap: 10px;
      margin-bottom: 16px;
    }

    .audit-field {
      display: flex;
      flex-direction: column;
      gap: 4px;
      font-size: 0.82rem;
      font-weight: 600;
      color: var(--text);
      min-width: 170px;
    }

    .audit-field--search {
      flex: 1 1 240px;
      max-width: 340px;
    }

    .audit-field select,
    .audit-field input {
      padding: 7px 10px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: var(--surface, var(--background));
      color: var(--text);
      font-size: 0.88rem;
    }

    .audit-clear-btn {
      padding: 8px 12px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: var(--surface, var(--background));
      color: var(--text);
      font-size: 0.86rem;
      font-weight: 600;
      cursor: pointer;
    }

    .audit-clear-btn:hover {
      border-color: var(--accent);
    }

    .audit-summary-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(210px, 1fr));
      gap: 12px;
      margin-bottom: 16px;
    }

    .audit-table-wrap {
      width: 100%;
      min-width: 0;
      min-height: calc(var(--audit-rows, 10) * 3.1rem + 2.75rem);
      overflow-x: auto;
      border: 1px solid var(--border);
      border-radius: 10px;
      transition: opacity 0.15s ease;
    }

    .audit-table-wrap--loading tbody {
      opacity: 0.6;
      pointer-events: none;
    }

    .audit-loading-text {
      font-size: 0.84rem;
      opacity: 0.78;
    }

    .audit-table {
      width: 100%;
      border-collapse: collapse;
      font-size: 0.9rem;
    }

    .audit-table th,
    .audit-table td {
      padding: 10px 12px;
      border-bottom: 1px solid var(--border);
      text-align: left;
      vertical-align: middle;
    }

    .audit-table thead th {
      position: sticky;
      top: 0;
      background: var(--surface, var(--background));
      z-index: 1;
      font-weight: 600;
      white-space: nowrap;
    }

    .audit-table tbody tr:last-child td {
      border-bottom: 0;
    }

    .audit-when {
      white-space: nowrap;
      font-variant-numeric: tabular-nums;
    }

    .audit-target-id {
      font-family: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;
      font-size: 0.82rem;
      opacity: 0.82;
      display: block;
      max-width: 180px;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .audit-details {
      max-width: 260px;
      overflow: hidden;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    .pill {
      display: inline-flex;
      align-items: center;
      padding: 2px 9px;
      border-radius: 999px;
      border: 1px solid var(--border);
      font-size: 0.78rem;
      font-weight: 600;
      white-space: nowrap;
      background: var(--surface, var(--background));
      color: var(--text);
    }

    .pill--role {
      border-color: var(--accent, #2563eb);
    }

    .pill--create {
      border-color: #10b981;
      color: #047857;
    }

    .pill--reset {
      border-color: #f59e0b;
      color: #b45309;
    }

    .pill--activate {
      border-color: #0ea5e9;
      color: #0369a1;
    }

    .pill--deactivate,
    .pill--delete {
      border-color: #ef4444;
      color: #b91c1c;
    }

    :host-context(.dark) .pill--create,
    :host-context([data-theme='dark']) .pill--create {
      color: #6ee7b7;
    }

    :host-context(.dark) .pill--reset,
    :host-context([data-theme='dark']) .pill--reset {
      color: #fcd34d;
    }

    :host-context(.dark) .pill--activate,
    :host-context([data-theme='dark']) .pill--activate {
      color: #7dd3fc;
    }

    :host-context(.dark) .pill--deactivate,
    :host-context(.dark) .pill--delete,
    :host-context([data-theme='dark']) .pill--deactivate,
    :host-context([data-theme='dark']) .pill--delete {
      color: #fca5a5;
    }

    .audit-paging {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 10px;
      margin-top: 12px;
      font-size: 0.88rem;
    }

    .audit-paging-controls {
      display: flex;
      align-items: center;
      gap: 8px;
    }

    .audit-page-btn {
      padding: 6px 12px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: var(--surface, var(--background));
      color: var(--text);
      font-weight: 600;
      font-size: 0.86rem;
      cursor: pointer;
    }

    .audit-page-btn:disabled {
      opacity: 0.5;
      cursor: not-allowed;
    }

    .audit-export-note {
      margin-top: 8px;
      font-size: 0.85rem;
      font-weight: 600;
      color: var(--text);
      opacity: 0.85;
    }

    .audit-empty-row td {
      text-align: center;
      padding: 24px 12px;
      opacity: 0.8;
    }

    @media (max-width: 720px) {
      .audit-field,
      .audit-field--search {
        min-width: 100%;
        max-width: 100%;
      }

      .audit-table thead {
        display: none;
      }

      .audit-table tbody tr {
        display: flex;
        flex-direction: column;
        gap: 6px;
        padding: 12px;
        border-bottom: 1px solid var(--border);
      }

      .audit-table tbody td {
        display: flex;
        justify-content: space-between;
        align-items: flex-start;
        gap: 10px;
        padding: 0;
        border-bottom: 0;
        text-align: right;
      }

      .audit-table tbody td::before {
        content: attr(data-label);
        font-weight: 600;
        opacity: 0.78;
        text-align: left;
        flex-shrink: 0;
      }

      .audit-details,
      .audit-target-id {
        max-width: 210px;
      }

      .audit-table tbody tr.audit-empty-row td {
        display: block;
        text-align: center;
        padding: 20px 12px;
      }

      .audit-table tbody tr.audit-empty-row td::before {
        content: none;
      }
    }

    @media print {
      .audit-filters-row,
      .audit-paging {
        display: none !important;
      }

      .audit-table-wrap {
        overflow: visible !important;
        border-color: #cccccc !important;
      }

      .audit-table thead th {
        position: static !important;
        background: #ffffff !important;
        color: #111111 !important;
      }

      .audit-details,
      .audit-target-id {
        max-width: none !important;
        white-space: normal !important;
      }

      .pill {
        border-color: #888888 !important;
        color: #111111 !important;
        background: #ffffff !important;
      }
    }
  `],
  template: `
    <div class="report-page">
      <div class="report-header">
        <div class="report-header-text">
          <h1 class="report-title">Audit Log</h1>
          <p class="report-subtitle">
            Read-only record of staff actions (Ethiopia time, UTC+3)
            @if (data(); as current) {
              · {{ current.fromDate }} to {{ current.toDate }}
            }
          </p>
        </div>
        <app-report-export-button
          [downloading]="exporting()"
          [disabled]="loading() || !data()"
          [error]="exportError()"
          (exportCsv)="onExportCsv()"
        />
      </div>

      @if (exportNotice()) {
        <div class="report-note no-print">{{ exportNotice() }}</div>
      }

      <app-report-date-filter
        [todayEthiopia]="data()?.todayEthiopia ?? lastTodayEthiopia()"
        [fromDate]="data()?.fromDate ?? ''"
        [toDate]="data()?.toDate ?? ''"
        [initialPreset]="''"
        (rangeChange)="onRangeChange($event)"
      />

      <div class="audit-filters-row no-print">
        <label class="audit-field">
          <span>Action</span>
          <select [ngModel]="selectedAction()" (ngModelChange)="onActionChange($event)">
            <option value="">All actions</option>
            @for (act of actionOptions(); track act) {
              <option [value]="act">{{ formatActionOption(act) }}</option>
            }
          </select>
        </label>

        <label class="audit-field">
          <span>Staff</span>
          <select [ngModel]="selectedActorId()" (ngModelChange)="onActorChange($event)">
            <option value="">All staff</option>
            @for (member of staffOptions(); track member.id) {
              <option [value]="member.id">{{ member.name }} ({{ member.role }})</option>
            }
          </select>
        </label>

        <label class="audit-field">
          <span>Role</span>
          <select [ngModel]="selectedRole()" (ngModelChange)="onRoleChange($event)">
            <option value="">All roles</option>
            @for (r of roleOptions(); track r) {
              <option [value]="r">{{ r }}</option>
            }
          </select>
        </label>

        <label class="audit-field">
          <span>Target type</span>
          <select [ngModel]="selectedTargetType()" (ngModelChange)="onTargetTypeChange($event)">
            <option value="">All target types</option>
            @for (tt of targetTypeOptions(); track tt) {
              <option [value]="tt">{{ tt }}</option>
            }
          </select>
        </label>

        <label class="audit-field audit-field--search">
          <span>Search</span>
          <input
            type="search"
            placeholder="Staff, target id, or details..."
            [ngModel]="searchInput()"
            (ngModelChange)="onSearchInput($event)"
            maxlength="100"
          />
        </label>

        <button type="button" class="audit-clear-btn" (click)="clearFilters()">
          Clear filters
        </button>
      </div>

      @if (loading() && !data()) {
        <div class="report-state">Loading audit log...</div>
      } @else if (error() && !data()) {
        <div class="report-state report-state--error" role="alert">{{ error() }}</div>
      } @else if (data(); as current) {
        <div class="audit-summary-grid">
          <div class="report-summary-card">
            <span class="report-summary-label">Total actions</span>
            <span class="report-summary-value">{{ current.summary.totalActions | number }}</span>
            <span class="report-summary-meta">{{ current.fromDate }} to {{ current.toDate }}</span>
          </div>

          <div class="report-summary-card">
            <span class="report-summary-label">Active staff</span>
            <span class="report-summary-value">{{ current.summary.activeStaff | number }}</span>
            <span class="report-summary-meta">Distinct actors in range</span>
          </div>
        </div>

        <div class="report-card">
          <h2 class="report-card-title">Actions by type</h2>
          <app-report-chart
            centerLabel="Total"
            [centerValue]="current.summary.totalActions > 0 ? '100.0%' : '0%'"
            [centerDisplayValue]="(current.summary.totalActions | number) ?? '0'"
            [totalCount]="current.summary.totalActions"
            [showTableHeader]="true"
            [tableComfort]="true"
            tableColumn1Label="Action"
            tableColumn2Label="Count"
            tableColumn3Label="Share"
            countUnit="actions"
            [items]="actionChartItems()"
            emptyMessage="No actions found for these filters."
          />
        </div>

        <div class="report-card">
          <h2 class="report-card-title">Activity log</h2>
          @if (error()) {
            <div class="report-state report-state--error" role="alert" style="margin-bottom: 12px; padding: 12px 14px;">
              {{ error() }}
            </div>
          }
          <div
            class="audit-table-wrap"
            [class.audit-table-wrap--loading]="loading()"
            [style.--audit-rows]="pageSize()"
          >
            <table class="audit-table">
              <thead>
                <tr>
                  <th>When</th>
                  <th>Staff</th>
                  <th>Role</th>
                  <th>Action</th>
                  <th>Target</th>
                  <th>Details</th>
                </tr>
              </thead>
              <tbody>
                @if (current.items.length === 0) {
                  <tr class="audit-empty-row">
                    <td colspan="6">No actions found for these filters.</td>
                  </tr>
                } @else {
                  @for (row of current.items; track row.id) {
                    <tr>
                      <td data-label="When" class="audit-when">{{ row.occurredAt }}</td>
                      <td data-label="Staff">{{ row.actorName }}</td>
                      <td data-label="Role">
                        <span class="pill pill--role">{{ row.actorRole }}</span>
                      </td>
                      <td data-label="Action">
                        <span class="pill" [ngClass]="actionPillClass(row.action)">
                          {{ row.action }}
                        </span>
                      </td>
                      <td data-label="Target">
                        <span>{{ row.targetType }}</span>
                        <span class="audit-target-id" [attr.title]="row.targetId">{{ row.targetId }}</span>
                      </td>
                      <td data-label="Details">
                        <span class="audit-details" [attr.title]="row.details">{{ row.details }}</span>
                      </td>
                    </tr>
                  }
                }
              </tbody>
            </table>
          </div>

          <div class="audit-paging">
            <span>
              @if (current.totalCount === 0) {
                Showing 0 of 0
              } @else {
                Showing {{ showingFrom() }} to {{ showingTo() }} of {{ current.totalCount | number }}
              }
            </span>

            <div class="audit-paging-controls">
              @if (loading()) {
                <span class="audit-loading-text" aria-live="polite">Loading...</span>
              }
              <label class="audit-page-size-label">
                <span>Rows per page</span>
                <select
                  class="audit-page-btn"
                  [ngModel]="pageSize()"
                  [disabled]="loading()"
                  (ngModelChange)="onPageSizeChange($event)"
                >
                  <option [ngValue]="10">10</option>
                  <option [ngValue]="25">25</option>
                  <option [ngValue]="50">50</option>
                </select>
              </label>
              <button
                type="button"
                class="audit-page-btn"
                [disabled]="loading() || current.page <= 1"
                (click)="goToPage(current.page - 1)"
              >
                Previous
              </button>
              <span>Page {{ current.page }} of {{ current.totalPages }}</span>
              <button
                type="button"
                class="audit-page-btn"
                [disabled]="loading() || current.page >= current.totalPages"
                (click)="goToPage(current.page + 1)"
              >
                Next
              </button>
            </div>
          </div>
        </div>
      }
    </div>
  `
})
export class AdminAuditLog implements OnInit, OnDestroy {
  private readonly service = inject(AdminAuditLogService);
  private readonly requests$ = new Subject<AdminAuditLogQueryParams>();
  private readonly searchTerms$ = new Subject<string>();
  private requestSub: Subscription | null = null;
  private searchSub: Subscription | null = null;

  readonly data = signal<AdminAuditLogResponseDto | null>(null);
  readonly loading = signal<boolean>(true);
  readonly error = signal<string | null>(null);
  readonly exporting = signal<boolean>(false);
  readonly exportError = signal<string | null>(null);
  readonly exportNotice = signal<string | null>(null);
  readonly lastTodayEthiopia = signal<string>('');

  readonly selectedAction = signal<string>('');
  readonly selectedActorId = signal<string>('');
  readonly selectedRole = signal<string>('');
  readonly selectedTargetType = signal<string>('');
  readonly searchInput = signal<string>('');
  readonly page = signal<number>(1);
  readonly pageSize = signal<number>(10);

  private currentRange: DateRangeSelection = {};
  private committedSearch = '';

  readonly actionOptions = computed<string[]>(() => this.data()?.filters.actions ?? []);
  readonly staffOptions = computed(() => this.data()?.filters.staff ?? []);
  readonly roleOptions = computed<string[]>(() => this.data()?.filters.roles ?? []);
  readonly targetTypeOptions = computed<string[]>(() => this.data()?.filters.targetTypes ?? []);

  readonly actionChartItems = computed<ReportChartItem[]>(() => {
    const current = this.data();
    if (!current) {
      return [];
    }
    return current.summary.byAction.map((item) => ({
      label: item.action,
      value: item.count,
      formattedValue: '',
      count: item.count
    }));
  });

  readonly showingFrom = computed<number>(() => {
    const current = this.data();
    if (!current || current.totalCount === 0) {
      return 0;
    }
    return (current.page - 1) * current.pageSize + 1;
  });

  readonly showingTo = computed<number>(() => {
    const current = this.data();
    if (!current || current.totalCount === 0) {
      return 0;
    }
    return Math.min(current.page * current.pageSize, current.totalCount);
  });

  ngOnInit(): void {
    this.requestSub = this.requests$
      .pipe(
        tap(() => {
          this.loading.set(true);
          this.error.set(null);
          this.exportError.set(null);
        }),
        switchMap((query) =>
          this.service.getAuditLogs(query).pipe(
            catchError((err: unknown) => {
              this.error.set(this.extractErrorMessage(err, 'Could not load audit log.'));
              return of(null);
            })
          )
        )
      )
      .subscribe((res) => {
        if (res) {
          if (res.totalPages >= 1 && res.page > res.totalPages) {
            this.page.set(res.totalPages);
            this.emitQuery();
            return;
          }
          this.data.set(res);
          this.lastTodayEthiopia.set(res.todayEthiopia);
        }
        this.loading.set(false);
      });

    this.searchSub = this.searchTerms$
      .pipe(debounceTime(400), distinctUntilChanged())
      .subscribe((term) => {
        this.committedSearch = term.trim();
        this.page.set(1);
        this.emitQuery();
      });

    this.emitQuery();
  }

  ngOnDestroy(): void {
    this.requestSub?.unsubscribe();
    this.searchSub?.unsubscribe();
  }

  onRangeChange(selection: DateRangeSelection): void {
    this.currentRange = selection;
    this.page.set(1);
    this.emitQuery();
  }

  onActionChange(value: string): void {
    this.selectedAction.set(value);
    this.page.set(1);
    this.emitQuery();
  }

  onActorChange(value: string): void {
    this.selectedActorId.set(value);
    this.page.set(1);
    this.emitQuery();
  }

  onRoleChange(value: string): void {
    this.selectedRole.set(value);
    this.page.set(1);
    this.emitQuery();
  }

  onTargetTypeChange(value: string): void {
    this.selectedTargetType.set(value);
    this.page.set(1);
    this.emitQuery();
  }

  onSearchInput(value: string): void {
    this.searchInput.set(value);
    this.searchTerms$.next(value);
  }

  clearFilters(): void {
    this.currentRange = {};
    this.selectedAction.set('');
    this.selectedActorId.set('');
    this.selectedRole.set('');
    this.selectedTargetType.set('');
    this.searchInput.set('');
    this.committedSearch = '';
    this.page.set(1);
    this.exportNotice.set(null);
    this.emitQuery();
  }

  onPageSizeChange(value: number): void {
    const size = Number(value);
    if (!Number.isFinite(size) || size <= 0) {
      return;
    }
    this.pageSize.set(size);
    this.page.set(1);
    this.emitQuery();
  }

  goToPage(nextPage: number): void {
    const current = this.data();
    if (!current || nextPage < 1 || nextPage > current.totalPages || nextPage === current.page) {
      return;
    }
    this.page.set(nextPage);
    this.emitQuery();
  }

  onExportCsv(): void {
    const current = this.data();
    if (!current || this.exporting()) {
      return;
    }

    this.exporting.set(true);
    this.exportError.set(null);
    this.exportNotice.set(null);

    this.service
      .exportCsv({
        fromDate: this.currentRange.fromDate,
        toDate: this.currentRange.toDate,
        action: this.selectedAction() || undefined,
        actorUserId: this.selectedActorId() || undefined,
        role: this.selectedRole() || undefined,
        targetType: this.selectedTargetType() || undefined,
        search: this.committedSearch || undefined
      })
      .subscribe({
        next: (response) => {
          const blob = response.body;
          if (blob) {
            const url = URL.createObjectURL(blob);
            const link = document.createElement('a');
            link.href = url;
            link.download = `audit_log_${current.fromDate}_to_${current.toDate}.csv`;
            link.click();
            URL.revokeObjectURL(url);
          }

          if (response.headers.get('X-Export-Capped') === 'true') {
            const total = response.headers.get('X-Export-Total-Count') ?? '';
            this.exportNotice.set(
              total
                ? `Export was capped at 5,000 rows (of ${total} matching rows).`
                : 'Export was capped at 5,000 rows.'
            );
          }

          this.exporting.set(false);
        },
        error: (err: unknown) => {
          this.exportError.set(this.extractErrorMessage(err, 'Could not export CSV.'));
          this.exporting.set(false);
        }
      });
  }

  formatActionOption(action: string): string {
    if (!action) {
      return '-';
    }
    return action.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/^./, (c) => c.toUpperCase());
  }

  formatShare(count: number, total: number): string {
    if (total <= 0) {
      return '0.0%';
    }
    return `${((count / total) * 100).toFixed(1)}%`;
  }

  actionPillClass(action: string): string {
    const lower = action.toLowerCase();
    if (lower.includes('create')) {
      return 'pill--create';
    }
    if (lower.includes('reset')) {
      return 'pill--reset';
    }
    if (lower.includes('deactivate')) {
      return 'pill--deactivate';
    }
    if (lower.includes('activate')) {
      return 'pill--activate';
    }
    if (lower.includes('delete')) {
      return 'pill--delete';
    }
    return '';
  }

  private emitQuery(): void {
    this.requests$.next({
      fromDate: this.currentRange.fromDate,
      toDate: this.currentRange.toDate,
      action: this.selectedAction() || undefined,
      actorUserId: this.selectedActorId() || undefined,
      role: this.selectedRole() || undefined,
      targetType: this.selectedTargetType() || undefined,
      search: this.committedSearch || undefined,
      page: this.page(),
      pageSize: this.pageSize()
    });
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
