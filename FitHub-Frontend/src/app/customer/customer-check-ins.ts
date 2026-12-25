import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

import { CustomerDataService, MyCheckInItem } from './customer-data.service';

interface CheckInMonthGroup {
  label: string;
  items: MyCheckInItem[];
}

@Component({
  selector: 'app-customer-check-ins',
  imports: [TranslatePipe, DatePipe],
  template: `
    <div class="customer-page-header reveal" style="--i: 0">
      <h1>{{ 'customer.checkIns.title' | translate }}</h1>
      <p>{{ 'customer.checkIns.subtitle' | translate }}</p>
    </div>

    @if (loading()) {
      <div class="customer-card skeleton-card" aria-busy="true">
        <div class="skeleton sk-big"></div>
        <div class="skeleton sk-line w-40"></div>
        <div class="skeleton sk-big"></div>
      </div>
    } @else if (loadError()) {
      <div class="customer-card error-card" role="alert">
        <p>{{ 'customer.checkIns.loadError' | translate }}</p>
        <button type="button" class="retry-btn" (click)="load()">
          {{ 'customer.common.retry' | translate }}
        </button>
      </div>
    } @else {
      <div class="summary-grid reveal" style="--i: 1">
        <div class="customer-card stat-card">
          <span class="stat-val">{{ thisMonthCount() }}</span>
          <span class="stat-label">{{ 'customer.checkIns.thisMonth' | translate }}</span>
        </div>
        <div class="customer-card stat-card">
          <span class="stat-val">{{ totalCount() }}</span>
          <span class="stat-label">{{ 'customer.checkIns.total' | translate }}</span>
        </div>
      </div>

      @if (groupedItems().length === 0) {
        <div class="customer-card empty-card reveal" style="--i: 2">
          <h2>{{ 'customer.checkIns.emptyTitle' | translate }}</h2>
          <p>{{ 'customer.checkIns.emptyDesc' | translate }}</p>
        </div>
      } @else {
        @for (group of groupedItems(); track group.label) {
          <section class="month-group reveal" style="--i: 2">
            <h2>{{ group.label }}</h2>
            <div class="visit-list">
              @for (item of group.items; track item.id) {
                <div class="customer-card visit-row">
                  <div>
                    <strong>{{ item.checkInDate | date: 'EEE, MMM d, y' }}</strong>
                    <span class="visit-time">{{ item.checkedInAtUtc | date: 'h:mm a' }}</span>
                  </div>
                  <div class="tags">
                    <span class="tag">{{ item.sourceType === 'DailyPass' ? ('customer.checkIns.sourceDailyPass' | translate) : ('customer.checkIns.sourceMembership' | translate) }}</span>
                    <span class="tag muted">{{ item.method === 'FaceId' ? ('customer.checkIns.methodFace' | translate) : ('customer.checkIns.methodManual' | translate) }}</span>
                    @if (item.isTrainingSession) {
                      <span class="tag accent">{{ 'customer.checkIns.trainingSession' | translate }}</span>
                    }
                  </div>
                </div>
              }
            </div>
          </section>
        }
      }
    }
  `,
  styles: `
    .summary-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 12px; margin-bottom: 20px; max-width: 520px; }
    .stat-card { display: flex; flex-direction: column; gap: 4px; }
    .stat-val { font-size: 2rem; font-weight: 900; color: var(--c-accent); line-height: 1.1; font-variant-numeric: tabular-nums; }
    .stat-label { font-size: 0.84rem; font-weight: 600; color: var(--c-muted); }
    .month-group { margin-bottom: 20px; }
    .month-group h2 { margin: 0 0 10px; font-size: 0.95rem; font-weight: 800; color: var(--c-muted); text-transform: uppercase; letter-spacing: 0.05em; }
    .visit-list { display: flex; flex-direction: column; gap: 10px; }
    .visit-row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 10px; padding: 14px 16px; }
    .visit-row strong { display: block; color: var(--c-text); }
    .visit-time { font-size: 0.82rem; color: var(--c-muted); }
    .tags { display: flex; flex-wrap: wrap; gap: 6px; }
    .tag { padding: 3px 9px; border-radius: 999px; font-size: 0.72rem; font-weight: 700; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-text); }
    .tag.muted { color: var(--c-muted); background: transparent; }
    .tag.accent { color: var(--c-accent); border-color: var(--c-accent); }
    .empty-card { text-align: center; padding: 36px 20px; }
    .empty-card h2 { margin: 0 0 6px; color: var(--c-text); }
    .empty-card p { margin: 0; color: var(--c-muted); }
    .error-card { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; }
    .error-card p { margin: 0; color: var(--c-danger); font-weight: 600; }
    .retry-btn { padding: 8px 14px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; cursor: pointer; }
    .skeleton-card { display: flex; flex-direction: column; gap: 12px; }
    .skeleton { border-radius: 10px; background: var(--c-card-hover); height: 14px; }
    .sk-big { height: 52px; }
    .w-40 { width: 40%; }
    .reveal { animation: fadeUp 0.4s ease both; animation-delay: calc(var(--i, 0) * 60ms); }
    @keyframes fadeUp { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: translateY(0); } }
    @media (prefers-reduced-motion: reduce) { .reveal { animation: none; } }
  `
})
export class CustomerCheckIns implements OnInit {
  private readonly data = inject(CustomerDataService);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly thisMonthCount = signal(0);
  protected readonly totalCount = signal(0);
  protected readonly items = signal<MyCheckInItem[]>([]);

  protected readonly groupedItems = computed<CheckInMonthGroup[]>(() => {
    const groups = new Map<string, MyCheckInItem[]>();
    const fmt = new Intl.DateTimeFormat('en-US', { month: 'long', year: 'numeric', timeZone: 'UTC' });

    for (const item of this.items()) {
      const [y, m] = item.checkInDate.split('-').map(Number);
      const label = y && m ? fmt.format(new Date(Date.UTC(y, m - 1, 1))) : item.checkInDate.slice(0, 7);
      const list = groups.get(label) ?? [];
      list.push(item);
      groups.set(label, list);
    }

    return Array.from(groups.entries()).map(([label, items]) => ({ label, items }));
  });

  ngOnInit() {
    this.load();
  }

  protected load() {
    this.loading.set(true);
    this.loadError.set(false);
    this.data.getMyCheckIns(200).subscribe({
      next: res => {
        this.thisMonthCount.set(res.thisMonthCount ?? 0);
        this.totalCount.set(res.totalCount ?? 0);
        this.items.set(res.items ?? []);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }
}
