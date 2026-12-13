import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { DailyPriceService } from '../landing/daily-price.service';
import { MembershipPackage } from '../membership-packages/membership-package';
import { MembershipPackageService } from '../membership-packages/membership-package.service';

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
                <a class="pill-btn accent-btn package-cta" routerLink="/register">Choose</a>
              </article>
            }
          </div>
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
  `]
})
export class PricingPage implements OnInit {
  private readonly packageService = inject(MembershipPackageService);
  private readonly dailyPriceService = inject(DailyPriceService);

  protected readonly packages = signal<MembershipPackage[]>([]);
  protected readonly packagesLoading = signal(true);
  protected readonly packagesError = signal(false);
  protected readonly dailyPrice = signal<number | null>(null);

  ngOnInit() {
    this.loadPackages();
    this.dailyPriceService.getDailyPrice().subscribe(res => {
      this.dailyPrice.set(res ? res.price : null);
    });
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
