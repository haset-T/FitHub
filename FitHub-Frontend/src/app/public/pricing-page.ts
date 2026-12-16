import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { DailyPriceService } from '../landing/daily-price.service';
import { MembershipPackage } from '../membership-packages/membership-package';
import { MembershipPackageService } from '../membership-packages/membership-package.service';
import { PaymentService } from '../payments/payment.service';

@Component({
  selector: 'app-pricing-page',
  imports: [RouterLink],
  template: `
    <section class="packages-section">
      <div class="container">
        <div class="packages-header">
          <h1 class="section-title">MEMBERSHIP PACKAGES</h1>
          @if (dailyPrice() !== null) {
            <div class="daily-pass-pill">
              <span>Daily pass: <strong>{{ dailyPrice() }}</strong></span>
              <span class="daily-note">Pay at the desk</span>
            </div>
          }
        </div>

        @if (paymentError()) {
          <div class="state-box state-error" role="alert">
            <p>{{ paymentError() }}</p>
          </div>
        }

        @if (packagesLoading()) {
          <div class="state-box">Loading packages...</div>
        } @else if (packagesError()) {
          <div class="state-box state-error">
            <p>We couldn't load membership packages right now.</p>
            <button type="button" class="pill-btn outline-btn" (click)="loadPackages()">Try again</button>
          </div>
        } @else if (packages().length === 0) {
          <div class="state-box">No membership packages are available right now.</div>
        } @else {
          <div class="packages-grid">
            @for (pkg of packages(); track pkg.id; let i = $index) {
              <article
                class="package-card"
                [class.package-highlighted]="isHighlightedPackage(i, packages().length)"
              >
                <div class="package-top">
                  <h2>{{ pkg.name }}</h2>
                  <div class="package-price">{{ pkg.price }}</div>
                  <div class="package-duration">{{ pkg.durationInMonths }} {{ pkg.durationInMonths === 1 ? 'month' : 'months' }}</div>
                </div>
                @if (isCustomer()) {
                  <div class="package-buy">
                    <label class="date-label">
                      <span>Start date</span>
                      <input
                        type="date"
                        class="date-input"
                        [min]="todayEthiopia"
                        [value]="getStartDate(pkg.id)"
                        (change)="setStartDate(pkg.id, $any($event.target).value)"
                        [disabled]="buyingPackageId() !== null || buyingDailyPass()"
                      />
                    </label>
                    <button
                      type="button"
                      class="pill-btn accent-btn package-cta"
                      (click)="buyMembership(pkg.id)"
                      [disabled]="buyingPackageId() !== null || buyingDailyPass()"
                    >
                      {{ buyingPackageId() === pkg.id ? 'Starting payment...' : 'Buy' }}
                    </button>
                  </div>
                } @else if (!isLoggedIn()) {
                  <a class="pill-btn accent-btn package-cta" routerLink="/register">Choose</a>
                }
              </article>
            }
          </div>

          @if (isCustomer()) {
            <section class="daily-pass-box">
              <div class="daily-pass-head">
                <div>
                  <h2>BUY DAILY PASS</h2>
                  <p class="daily-sub">Pick up to 7 individual dates (today up to 6 days ahead).</p>
                </div>
                @if (dailyPrice() !== null) {
                  <div class="daily-price-tag">{{ dailyPrice() }} ETB / day</div>
                }
              </div>

              @if (dailyPrice() === null) {
                <p class="daily-unavailable">Daily pass is not available right now.</p>
                <button type="button" class="pill-btn accent-btn" disabled>Buy Daily Pass</button>
              } @else {
                <div class="daily-picker-row">
                  <input
                    type="date"
                    class="date-input"
                    [min]="todayEthiopia"
                    [max]="maxDailyPassDate"
                    [value]="dailyDateInput()"
                    (change)="dailyDateInput.set($any($event.target).value)"
                    [disabled]="buyingDailyPass() || buyingPackageId() !== null"
                  />
                  <button
                    type="button"
                    class="pill-btn outline-btn"
                    (click)="addDailyDate()"
                    [disabled]="selectedDailyDates().length >= 7 || buyingDailyPass() || buyingPackageId() !== null"
                  >
                    Add date
                  </button>
                </div>

                @if (selectedDailyDates().length > 0) {
                  <div class="date-chips">
                    @for (d of selectedDailyDates(); track d) {
                      <span class="date-chip">
                        {{ d }}
                        <button
                          type="button"
                          class="chip-remove"
                          (click)="removeDailyDate(d)"
                          [disabled]="buyingDailyPass()"
                          aria-label="Remove date"
                        >
                          &times;
                        </button>
                      </span>
                    }
                  </div>
                }

                <div class="daily-summary">
                  <span>
                    {{ selectedDailyDates().length }}
                    {{ selectedDailyDates().length === 1 ? 'day' : 'days' }}
                    &middot; Total: <strong>{{ dailyTotal() }} ETB</strong>
                  </span>
                  <button
                    type="button"
                    class="pill-btn accent-btn"
                    (click)="buyDailyPass()"
                    [disabled]="selectedDailyDates().length === 0 || buyingDailyPass() || buyingPackageId() !== null"
                  >
                    {{ buyingDailyPass() ? 'Starting payment...' : 'Buy Daily Pass' }}
                  </button>
                </div>
              }
            </section>
          }
        }
      </div>
    </section>
  `,
  styles: [`
    .container {
      width: 100%;
      padding-inline: 5%;
    }

    .packages-section {
      background: var(--surface);
      border-top: 1px solid var(--border);
      border-radius: 48px 48px 0 0;
      padding: 64px 0 72px;
      margin-top: 24px;
    }

    .packages-header {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
      flex-wrap: wrap;
      margin-bottom: 28px;
    }

    .section-title {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      letter-spacing: 0.02em;
      font-size: clamp(2rem, 4vw, 2.8rem);
      margin: 0;
      line-height: 1.05;
    }

    .daily-pass-pill {
      display: inline-flex;
      align-items: center;
      gap: 10px;
      padding: 8px 16px;
      border-radius: 999px;
      border: 1px solid var(--border);
      background: var(--background);
      font-size: 0.92rem;
    }

    .daily-note {
      opacity: 0.75;
    }

    .packages-grid {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(250px, 1fr));
      gap: 20px;
      align-items: stretch;
    }

    .package-card {
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      gap: 20px;
      padding: 28px 24px;
      border-radius: 28px;
      border: 1px solid var(--border);
      background: var(--background);
    }

    .package-highlighted {
      border-color: var(--accent);
      box-shadow: 0 0 24px color-mix(in srgb, var(--glow) 45%, transparent);
    }

    .package-top h2 {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      font-size: 1.6rem;
      margin: 0 0 8px;
    }

    .package-price {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-size: 2.5rem;
      font-weight: 800;
      color: var(--accent);
      line-height: 1;
    }

    .package-duration {
      margin-top: 6px;
      font-size: 0.9rem;
      opacity: 0.8;
    }

    .pill-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      padding: 11px 24px;
      border-radius: 999px;
      font-weight: 600;
      font-size: 0.95rem;
      text-decoration: none;
      border: 1px solid transparent;
      cursor: pointer;
    }

    .accent-btn {
      background: var(--accent);
      color: var(--background);
      border-color: var(--accent);
    }

    .outline-btn {
      background: transparent;
      color: var(--text);
      border-color: var(--border);
    }

    .package-cta {
      width: 100%;
    }

    .state-box {
      padding: 28px;
      border-radius: 20px;
      border: 1px solid var(--border);
      background: var(--background);
      text-align: center;
    }

    .state-error {
      border-color: var(--danger);
      color: var(--danger);
    }

    .state-error p {
      margin: 0 0 12px;
    }

    .package-buy {
      display: flex;
      flex-direction: column;
      gap: 10px;
      margin-top: 14px;
    }

    .date-label {
      display: flex;
      flex-direction: column;
      gap: 6px;
      font-size: 0.85rem;
      opacity: 0.9;
    }

    .date-input {
      padding: 8px 12px;
      border-radius: 10px;
      border: 1px solid var(--border);
      background: var(--background);
      color: var(--foreground);
      font-size: 0.92rem;
    }

    .daily-pass-box {
      margin-top: 32px;
      padding: 24px;
      border-radius: 24px;
      border: 1px solid var(--border);
      background: var(--background);
    }

    .daily-pass-head {
      display: flex;
      align-items: flex-start;
      justify-content: space-between;
      gap: 16px;
      flex-wrap: wrap;
      margin-bottom: 16px;
    }

    .daily-pass-head h2 {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      margin: 0 0 4px;
    }

    .daily-sub {
      margin: 0;
      font-size: 0.9rem;
      opacity: 0.78;
    }

    .daily-price-tag {
      font-weight: 700;
      padding: 6px 14px;
      border-radius: 999px;
      border: 1px solid var(--border);
    }

    .daily-picker-row {
      display: flex;
      gap: 10px;
      flex-wrap: wrap;
      align-items: center;
    }

    .date-chips {
      display: flex;
      flex-wrap: wrap;
      gap: 8px;
      margin-top: 14px;
    }

    .date-chip {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      padding: 6px 12px;
      border-radius: 999px;
      border: 1px solid var(--border);
      background: var(--surface);
      font-size: 0.88rem;
    }

    .chip-remove {
      background: none;
      border: none;
      color: inherit;
      cursor: pointer;
      font-size: 1.05rem;
      line-height: 1;
      padding: 0;
    }

    .daily-summary {
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
      flex-wrap: wrap;
      margin-top: 18px;
    }

    .daily-unavailable {
      margin: 0 0 12px;
      opacity: 0.85;
    }
  `]
})
export class PricingPage implements OnInit {
  private readonly packageService = inject(MembershipPackageService);
  private readonly dailyPriceService = inject(DailyPriceService);
  private readonly auth = inject(AuthService);
  private readonly paymentService = inject(PaymentService);

  protected readonly packages = signal<MembershipPackage[]>([]);
  protected readonly packagesLoading = signal(true);
  protected readonly packagesError = signal(false);
  protected readonly dailyPrice = signal<number | null>(null);

  protected readonly isLoggedIn = computed(() => this.auth.user() !== null);
  protected readonly isCustomer = this.auth.isCustomer;

  protected readonly todayEthiopia = this.formatEthiopiaDate(0);
  protected readonly maxDailyPassDate = this.formatEthiopiaDate(6);

  private readonly startDates = signal<Record<number, string>>({});
  protected readonly dailyDateInput = signal(this.todayEthiopia);
  protected readonly selectedDailyDates = signal<string[]>([]);
  protected readonly dailyTotal = computed(() => {
    const price = this.dailyPrice();
    return price === null ? 0 : price * this.selectedDailyDates().length;
  });

  protected readonly buyingPackageId = signal<number | null>(null);
  protected readonly buyingDailyPass = signal(false);
  protected readonly paymentError = signal<string | null>(null);

  ngOnInit() {
    if (this.auth.user() === null) {
      this.auth.loadCurrentUser().subscribe();
    }
    this.loadPackages();
    this.dailyPriceService.getDailyPrice().subscribe(res => {
      this.dailyPrice.set(res ? res.price : null);
    });
  }

  protected getStartDate(packageId: number): string {
    return this.startDates()[packageId] ?? this.todayEthiopia;
  }

  protected setStartDate(packageId: number, value: string) {
    this.startDates.update(curr => ({ ...curr, [packageId]: value || this.todayEthiopia }));
  }

  protected addDailyDate() {
    this.paymentError.set(null);
    const date = this.dailyDateInput();
    if (!date || date < this.todayEthiopia || date > this.maxDailyPassDate) {
      this.paymentError.set('Please pick a date between today and 6 days ahead.');
      return;
    }
    const current = this.selectedDailyDates();
    if (current.includes(date)) {
      this.paymentError.set('That date is already selected.');
      return;
    }
    if (current.length >= 7) {
      this.paymentError.set('You can pick at most 7 dates.');
      return;
    }
    this.selectedDailyDates.set([...current, date].sort());
  }

  protected removeDailyDate(date: string) {
    this.selectedDailyDates.update(curr => curr.filter(d => d !== date));
  }

  protected buyMembership(packageId: number) {
    this.paymentError.set(null);
    this.buyingPackageId.set(packageId);

    this.paymentService
      .initializeChapa({
        membershipPackageId: packageId,
        startDate: this.getStartDate(packageId)
      })
      .subscribe({
        next: res => {
          window.location.href = res.checkoutUrl;
        },
        error: err => {
          this.buyingPackageId.set(null);
          this.paymentError.set(err?.error?.detail ?? 'Could not start payment. Please try again.');
        }
      });
  }

  protected buyDailyPass() {
    const dates = this.selectedDailyDates();
    if (dates.length === 0) return;

    this.paymentError.set(null);
    this.buyingDailyPass.set(true);

    this.paymentService
      .initializeChapa({ dailyPassDates: dates })
      .subscribe({
        next: res => {
          window.location.href = res.checkoutUrl;
        },
        error: err => {
          this.buyingDailyPass.set(false);
          this.paymentError.set(err?.error?.detail ?? 'Could not start payment. Please try again.');
        }
      });
  }

  private formatEthiopiaDate(offsetDays: number): string {
    const nowUtcMs = Date.now();
    const ethiopiaMs = nowUtcMs + 3 * 60 * 60 * 1000 + offsetDays * 24 * 60 * 60 * 1000;
    const d = new Date(ethiopiaMs);
    const y = d.getUTCFullYear();
    const m = String(d.getUTCMonth() + 1).padStart(2, '0');
    const day = String(d.getUTCDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }

  protected loadPackages() {
    this.packagesLoading.set(true);
    this.packagesError.set(false);

    this.packageService.getActive().subscribe({
      next: items => {
        this.packages.set(items);
        this.packagesLoading.set(false);
      },
      error: () => {
        this.packagesError.set(true);
        this.packagesLoading.set(false);
      }
    });
  }

  protected isHighlightedPackage(index: number, total: number): boolean {
    if (total === 0) return false;
    return index === Math.floor(total / 2);
  }
}
