import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

import { PaymentService } from '../payments/payment.service';

@Component({
  selector: 'app-customer-payment-result',
  imports: [RouterLink],
  template: `
    <div class="result-wrap">
      <div class="customer-card result-card">
        @switch (state()) {
          @case ('Checking') {
            <h1>Checking payment...</h1>
            <p class="msg">Please wait while we verify your payment with Chapa.</p>
          }
          @case ('Paid') {
            <span class="badge ok">Paid</span>
            <h1>Payment Successful!</h1>
            <p class="msg">{{ message() }}</p>
            @if (amountPaid() !== null) {
              <p class="amount">Amount paid: <strong>{{ amountPaid() }} {{ currency() }}</strong></p>
            }
            <div class="actions">
              <a routerLink="/customer/home" class="primary-btn">Go to Home</a>
              <a routerLink="/customer/membership" class="ghost-btn">My Membership</a>
            </div>
          }
          @case ('Pending') {
            <span class="badge warn">Pending</span>
            <h1>Payment Pending</h1>
            <p class="msg">{{ message() }}</p>
            <div class="actions">
              <button type="button" class="primary-btn" (click)="verify()">Check again</button>
              <a routerLink="/customer/buy" class="ghost-btn">Back to Buy</a>
            </div>
          }
          @default {
            <span class="badge err">Not completed</span>
            <h1>Payment Failed</h1>
            <p class="msg">{{ message() }}</p>
            <div class="actions">
              <a routerLink="/customer/buy" class="primary-btn">Try again or Pay at desk</a>
              <a routerLink="/customer/home" class="ghost-btn">Go to Home</a>
            </div>
          }
        }
      </div>
    </div>
  `,
  styles: `
    .result-wrap { display: flex; justify-content: center; padding: 32px 0; }
    .result-card { max-width: 520px; width: 100%; display: flex; flex-direction: column; gap: 14px; text-align: center; align-items: center; }
    h1 { margin: 0; font-size: 1.65rem; font-weight: 900; color: var(--c-text); }
    .msg { margin: 0; color: var(--c-muted); line-height: 1.5; }
    .amount { margin: 0; color: var(--c-text); }
    .badge { padding: 4px 12px; border-radius: 999px; font-size: 0.75rem; font-weight: 800; text-transform: uppercase; }
    .badge.ok { background: rgba(34, 197, 94, 0.16); color: #22c55e; }
    .badge.warn { background: rgba(245, 158, 11, 0.16); color: #f59e0b; }
    .badge.err { background: rgba(239, 68, 68, 0.16); color: var(--c-danger); }
    .actions { display: flex; flex-wrap: wrap; gap: 10px; justify-content: center; margin-top: 6px; }
    .primary-btn { padding: 10px 16px; border-radius: 12px; border: 1px solid var(--c-accent); background: var(--c-accent); color: var(--c-accent-contrast); font-weight: 700; text-decoration: none; cursor: pointer; }
    .ghost-btn { padding: 10px 16px; border-radius: 12px; border: 1px solid var(--c-border); background: transparent; color: var(--c-text); font-weight: 700; text-decoration: none; }
  `
})
export class CustomerPaymentResult implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly payments = inject(PaymentService);

  protected readonly state = signal<'Checking' | 'Paid' | 'Pending' | 'Failed'>('Checking');
  protected readonly message = signal('');
  protected readonly amountPaid = signal<number | null>(null);
  protected readonly currency = signal('ETB');

  ngOnInit() {
    this.verify();
  }

  protected verify() {
    const txRef =
      this.route.snapshot.queryParamMap.get('tx_ref') ??
      this.route.snapshot.queryParamMap.get('trx_ref') ??
      '';

    if (!txRef) {
      this.state.set('Failed');
      this.message.set('Missing payment reference. Please try again from Buy / Renew.');
      return;
    }

    this.state.set('Checking');
    this.payments.verifyChapa(txRef).subscribe({
      next: res => {
        this.amountPaid.set(res.amountPaid ?? null);
        this.currency.set(res.currency ?? 'ETB');
        this.message.set(res.message ?? '');
        if (res.status === 'Paid' || res.status === 'PaidNeedsReview') {
          this.state.set('Paid');
        } else if (res.status === 'Pending') {
          this.state.set('Pending');
        } else {
          this.state.set('Failed');
        }
      },
      error: () => {
        this.state.set('Failed');
        this.message.set('We could not verify this payment right now.');
      }
    });
  }
}
