import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { MembershipPackage } from '../membership-packages/membership-package';
import { MembershipPackageService } from '../membership-packages/membership-package.service';
import { PaymentService } from '../payments/payment.service';
import {
  CustomerDataService,
  CustomerMembershipQuote
} from './customer-data.service';

@Component({
  selector: 'app-customer-buy',
  imports: [RouterLink, FormsModule, DatePipe, DecimalPipe],
  template: `
    <div class="customer-page-header reveal" style="--i: 0">
      <a routerLink="/customer/membership" class="back-link">&larr; My Membership</a>
      <h1>Buy or Renew Membership</h1>
      <p>Choose your package, pick a start date (up to 30 days ahead), and pay with Chapa or at the desk.</p>
    </div>

    @if (packagesLoading()) {
      <div class="customer-card">Loading packages...</div>
    } @else if (packagesError()) {
      <div class="customer-card error-card" role="alert">
        <p>{{ packagesError() }}</p>
        <button type="button" class="retry-btn" (click)="loadPackages()">Retry</button>
      </div>
    } @else {
      <div class="buy-grid">
        <!-- Step 1: Packages -->
        <section class="customer-card reveal" style="--i: 1">
          <h2>1. Choose a package</h2>
          <div class="pkg-grid">
            @for (pkg of packages(); track pkg.id) {
              <button
                type="button"
                class="pkg-card"
                [class.is-selected]="selectedPackageId() === pkg.id"
                (click)="selectPackage(pkg.id)"
              >
                <span class="pkg-name">{{ pkg.name }}</span>
                <span class="pkg-dur">{{ pkg.durationInMonths }} {{ pkg.durationInMonths === 1 ? 'month' : 'months' }}</span>
                <strong class="pkg-price">{{ pkg.price | number: '1.2-2' }} ETB</strong>
              </button>
            }
          </div>
        </section>

        <!-- Step 2 & 3: Start Date, Quote & Pay -->
        <section class="customer-card reveal" style="--i: 2">
          <h2>2. Start date &amp; summary</h2>

          @if (!selectedPackageId()) {
            <p class="muted">Select a package to see your price, discount, and start date options.</p>
          } @else {
            <label class="date-field">
              <span>Start date (max 30 days ahead)</span>
              <input
                type="date"
                [min]="minDate"
                [max]="maxDate"
                [(ngModel)]="startDate"
                (change)="loadQuote()"
                [disabled]="submitting()"
              />
            </label>

            @if (quoteLoading()) {
              <p class="muted">Calculating price...</p>
            } @else if (quoteError()) {
              <div class="banner error" role="alert">{{ quoteError() }}</div>
            } @else if (quote(); as q) {
              <div class="quote-box">
                <div class="q-row"><span>Package</span><strong>{{ q.packageName }}</strong></div>
                <div class="q-row"><span>Dates</span><strong>{{ q.startDate | date: 'MMM d, y' }} &rarr; {{ q.endDate | date: 'MMM d, y' }}</strong></div>
                <div class="q-row"><span>Regular price</span><span>{{ q.originalPrice | number: '1.2-2' }} {{ q.currency }}</span></div>
                @if (q.discountPercentage) {
                  <div class="q-row discount">
                    <span>Discount ({{ q.discountOfferName || 'Offer' }})</span>
                    <strong>-{{ q.discountPercentage }}%</strong>
                  </div>
                }
                <div class="q-row total">
                  <span>Total</span>
                  <strong>{{ q.finalPrice | number: '1.2-2' }} {{ q.currency }}</strong>
                </div>
                @if (q.discountMessage) {
                  <p class="q-note">{{ q.discountMessage }}</p>
                }
              </div>

              @if (q.hasOverlap) {
                <div class="banner error" role="alert">
                  You already have an active or overlapping membership for those dates. Pick a later start date after your current plan ends.
                </div>
              }

              @if (actionError()) {
                <div class="banner error" role="alert">{{ actionError() }}</div>
              }

              <div class="pay-actions">
                <button
                  type="button"
                  class="primary-btn"
                  [disabled]="submitting() || q.hasOverlap"
                  (click)="payWithChapa()"
                >
                  {{ submittingMethod() === 'chapa' ? 'Redirecting to Chapa...' : 'Pay with Chapa' }}
                </button>

                <button
                  type="button"
                  class="ghost-btn"
                  [disabled]="submitting() || q.hasOverlap"
                  (click)="payAtDesk()"
                >
                  {{ submittingMethod() === 'desk' ? 'Sending request...' : 'Pay at the desk' }}
                </button>
              </div>
              <p class="desk-hint">
                Desk requests hold your price &amp; discount for 3 days. Your membership starts once reception confirms payment.
              </p>
            }
          }
        </section>
      </div>
    }
  `,
  styles: `
    .back-link { display: inline-block; margin-bottom: 8px; color: var(--c-accent); font-weight: 700; text-decoration: none; font-size: 0.88rem; }
    .buy-grid { display: grid; grid-template-columns: 1fr; gap: 16px; }
    @media (min-width: 900px) { .buy-grid { grid-template-columns: minmax(0, 1.15fr) minmax(0, 1fr); align-items: start; } }
    h2 { margin: 0 0 14px; font-size: 1.05rem; font-weight: 800; color: var(--c-text); }
    .pkg-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(160px, 1fr)); gap: 10px; }
    .pkg-card {
      display: flex; flex-direction: column; align-items: flex-start; gap: 4px;
      padding: 14px; border-radius: 14px; border: 2px solid var(--c-border);
      background: transparent; color: var(--c-text); cursor: pointer; text-align: left;
    }
    .pkg-card:hover { background: var(--c-card-hover); box-shadow: none; }
    .pkg-card.is-selected { border-color: var(--c-accent); background: var(--c-accent-soft); }
    .pkg-name { font-weight: 800; font-size: 0.98rem; }
    .pkg-dur { font-size: 0.8rem; color: var(--c-muted); }
    .pkg-price { margin-top: 6px; font-size: 1.1rem; color: var(--c-accent); }
    .date-field { display: flex; flex-direction: column; gap: 6px; font-size: 0.84rem; font-weight: 600; color: var(--c-muted); margin-bottom: 14px; }
    input[type='date'] { padding: 10px 12px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-bg); color: var(--c-text); font: inherit; }
    .quote-box { display: flex; flex-direction: column; gap: 8px; padding: 14px; border-radius: 12px; background: var(--c-accent-soft); border: 1px solid var(--c-border); margin-bottom: 14px; }
    .q-row { display: flex; justify-content: space-between; gap: 12px; font-size: 0.9rem; color: var(--c-text); }
    .q-row.discount { color: #22c55e; }
    .q-row.total { padding-top: 8px; border-top: 1px solid var(--c-border); font-size: 1.05rem; }
    .q-row.total strong { color: var(--c-accent); }
    .q-note { margin: 4px 0 0; font-size: 0.82rem; color: var(--c-muted); }
    .pay-actions { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 10px; }
    .primary-btn { flex: 1; min-width: 150px; padding: 11px 16px; border-radius: 12px; border: 1px solid var(--c-accent); background: var(--c-accent); color: var(--c-accent-contrast); font-weight: 800; cursor: pointer; }
    .ghost-btn { flex: 1; min-width: 150px; padding: 11px 16px; border-radius: 12px; border: 1px solid var(--c-border); background: transparent; color: var(--c-text); font-weight: 700; cursor: pointer; }
    .primary-btn:disabled, .ghost-btn:disabled { opacity: 0.55; cursor: not-allowed; }
    .desk-hint { margin: 0; font-size: 0.8rem; color: var(--c-muted); }
    .muted { margin: 0; color: var(--c-muted); font-size: 0.9rem; }
    .banner.error { padding: 10px 12px; border-radius: 10px; margin-bottom: 12px; background: rgba(239, 68, 68, 0.14); color: var(--c-danger); border: 1px solid rgba(239, 68, 68, 0.3); font-size: 0.88rem; font-weight: 600; }
    .error-card { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; color: var(--c-danger); }
    .retry-btn { padding: 8px 14px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; cursor: pointer; }
    .reveal { animation: fadeUp 0.4s ease both; animation-delay: calc(var(--i, 0) * 60ms); }
    @keyframes fadeUp { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: translateY(0); } }
    @media (prefers-reduced-motion: reduce) { .reveal { animation: none; } }
  `
})
export class CustomerBuy implements OnInit {
  private readonly pkgService = inject(MembershipPackageService);
  private readonly data = inject(CustomerDataService);
  private readonly paymentService = inject(PaymentService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  protected readonly packagesLoading = signal(true);
  protected readonly packagesError = signal('');
  protected readonly packages = signal<MembershipPackage[]>([]);

  protected readonly selectedPackageId = signal<number | null>(null);
  protected readonly quoteLoading = signal(false);
  protected readonly quoteError = signal('');
  protected readonly quote = signal<CustomerMembershipQuote | null>(null);

  protected readonly submitting = signal(false);
  protected readonly submittingMethod = signal<'chapa' | 'desk' | null>(null);
  protected readonly actionError = signal('');

  protected readonly minDate = this.toIsoDate(new Date());
  protected readonly maxDate = this.toIsoDate(new Date(Date.now() + 30 * 86_400_000));
  protected startDate = this.minDate;

  ngOnInit() {
    this.loadPackages();
  }

  protected loadPackages() {
    this.packagesLoading.set(true);
    this.packagesError.set('');
    this.pkgService.getActive().subscribe({
      next: list => {
        const active = list ?? [];
        this.packages.set(active);
        this.packagesLoading.set(false);

        const paramId = Number(this.route.snapshot.queryParamMap.get('packageId'));
        if (paramId && active.some(p => p.id === paramId)) {
          this.selectPackage(paramId);
        } else if (active.length === 1) {
          this.selectPackage(active[0].id);
        }
      },
      error: () => {
        this.packagesError.set('Could not load membership packages.');
        this.packagesLoading.set(false);
      }
    });
  }

  protected selectPackage(id: number) {
    this.selectedPackageId.set(id);
    this.actionError.set('');
    this.loadQuote();
  }

  protected loadQuote() {
    const pkgId = this.selectedPackageId();
    if (!pkgId) return;
    this.quoteLoading.set(true);
    this.quoteError.set('');
    this.quote.set(null);

    this.data.getMyMembershipQuote(pkgId, this.startDate).subscribe({
      next: q => {
        this.quote.set(q);
        this.quoteLoading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.quoteError.set(err.error?.detail ?? 'Could not calculate price.');
        this.quoteLoading.set(false);
      }
    });
  }

  protected payWithChapa() {
    const pkgId = this.selectedPackageId();
    if (!pkgId || this.submitting()) return;
    this.submitting.set(true);
    this.submittingMethod.set('chapa');
    this.actionError.set('');

    this.paymentService
      .initializeChapa({
        membershipPackageId: pkgId,
        startDate: this.startDate
      })
      .subscribe({
        next: res => {
          window.location.href = res.checkoutUrl;
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.submittingMethod.set(null);
          this.actionError.set(err.error?.detail ?? 'Could not start Chapa payment.');
        }
      });
  }

  protected payAtDesk() {
    const pkgId = this.selectedPackageId();
    if (!pkgId || this.submitting()) return;
    this.submitting.set(true);
    this.submittingMethod.set('desk');
    this.actionError.set('');

    this.data.createMyMembershipRequest(pkgId, this.startDate).subscribe({
      next: () => {
        this.router.navigateByUrl('/customer/membership');
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.submittingMethod.set(null);
        this.actionError.set(err.error?.detail ?? 'Could not create desk payment request.');
      }
    });
  }

  private toIsoDate(d: Date): string {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }
}
