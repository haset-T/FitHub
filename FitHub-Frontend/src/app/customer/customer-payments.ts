import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

import { CustomerDataService, MyPayment } from './customer-data.service';

@Component({
  selector: 'app-customer-payments',
  imports: [TranslatePipe, DatePipe, DecimalPipe],
  template: `
    <div class="customer-page-header reveal" style="--i: 0">
      <h1>{{ 'customer.payments.title' | translate }}</h1>
      <p>{{ 'customer.payments.subtitle' | translate }}</p>
    </div>

    @if (loading()) {
      <div class="customer-card skeleton-card" aria-busy="true">
        <div class="skeleton sk-line w-40"></div>
        <div class="skeleton sk-big"></div>
        <div class="skeleton sk-big"></div>
      </div>
    } @else if (loadError()) {
      <div class="customer-card error-card" role="alert">
        <p>{{ 'customer.payments.loadError' | translate }}</p>
        <button type="button" class="retry-btn" (click)="load()">
          {{ 'customer.common.retry' | translate }}
        </button>
      </div>
    } @else if (payments().length === 0) {
      <div class="customer-card empty-card reveal" style="--i: 1">
        <h2>{{ 'customer.payments.emptyTitle' | translate }}</h2>
        <p>{{ 'customer.payments.emptyDesc' | translate }}</p>
      </div>
    } @else {
      <div class="payments-list reveal" style="--i: 1">
        @for (p of payments(); track p.id) {
          <article class="customer-card payment-card">
            <div class="pay-top">
              <div>
                <strong>{{ p.packageName || ('customer.payments.deskOrDaily' | translate) }}</strong>
                <span class="pay-date">{{ (p.paidAtUtc || p.createdAtUtc) | date: 'MMM d, y · h:mm a' : '+0300' }}</span>
              </div>
              <span class="pay-amount">{{ p.amountPaid | number: '1.2-2' }} {{ p.currency }}</span>
            </div>
            <div class="pay-bottom">
              <span class="pill">{{ p.paymentMethod }}</span>
              <span class="pill status" [attr.data-status]="p.status">{{ p.status }}</span>
              @if (p.txRef) {
                <span class="tx-ref">{{ p.txRef }}</span>
              }
            </div>
          </article>
        }
      </div>
    }
  `,
  styles: `
    .payments-list { display: flex; flex-direction: column; gap: 12px; }
    .payment-card { display: flex; flex-direction: column; gap: 12px; }
    .pay-top { display: flex; flex-wrap: wrap; align-items: flex-start; justify-content: space-between; gap: 10px; }
    .pay-top strong { display: block; font-size: 1rem; color: var(--c-text); }
    .pay-date { display: block; font-size: 0.82rem; color: var(--c-muted); margin-top: 2px; }
    .pay-amount { font-size: 1.15rem; font-weight: 800; color: var(--c-accent); font-variant-numeric: tabular-nums; }
    .pay-bottom { display: flex; flex-wrap: wrap; align-items: center; gap: 8px; }
    .pill { padding: 3px 10px; border-radius: 999px; font-size: 0.74rem; font-weight: 700; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-text); }
    .pill.status[data-status='Paid'] { color: #22c55e; border-color: rgba(34, 197, 94, 0.35); background: rgba(34, 197, 94, 0.12); }
    .pill.status[data-status='Pending'] { color: #f59e0b; border-color: rgba(245, 158, 11, 0.35); background: rgba(245, 158, 11, 0.12); }
    .pill.status[data-status='Failed'] { color: var(--c-danger); border-color: rgba(239, 68, 68, 0.35); background: rgba(239, 68, 68, 0.12); }
    .tx-ref { margin-left: auto; font-size: 0.78rem; color: var(--c-muted); font-family: monospace; word-break: break-all; }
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
export class CustomerPayments implements OnInit {
  private readonly data = inject(CustomerDataService);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly payments = signal<MyPayment[]>([]);

  ngOnInit() {
    this.load();
  }

  protected load() {
    this.loading.set(true);
    this.loadError.set(false);
    this.data.getMyPayments().subscribe({
      next: list => {
        this.payments.set(list ?? []);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }
}
