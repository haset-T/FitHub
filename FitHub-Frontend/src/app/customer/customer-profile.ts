import { Component, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';

import { AuthService } from '../auth/auth.service';
import { ThemeService } from '../theme/theme.service';
import { CustomerColorTheme, CustomerThemeService } from './customer-theme.service';

@Component({
  selector: 'app-customer-profile',
  imports: [TranslatePipe, RouterLink],
  template: `
    <div class="customer-page-header">
      <h1>{{ 'customer.profile.title' | translate }}</h1>
      <p>{{ 'customer.profile.subtitle' | translate }}</p>
    </div>

    <div class="profile-grid">
      <section class="customer-card appearance-card">
        <div class="card-head">
          <h2>{{ 'customer.profile.appearance' | translate }}</h2>
          <p>{{ 'customer.profile.appearanceHint' | translate }}</p>
        </div>

        <div class="control-block">
          <span class="control-label">{{ 'customer.theme.label' | translate }}</span>
          <div class="theme-grid" role="group" [attr.aria-label]="'customer.theme.label' | translate">
            @for (palette of customerTheme.availableThemes; track palette) {
              <button
                type="button"
                class="theme-option"
                [class.is-active]="customerTheme.colorTheme() === palette"
                [attr.aria-pressed]="customerTheme.colorTheme() === palette"
                (click)="selectTheme(palette)"
              >
                <span class="swatch" [attr.data-swatch]="palette" aria-hidden="true"></span>
                <span>{{ ('customer.theme.' + palette) | translate }}</span>
              </button>
            }
          </div>
        </div>

        <div class="control-block mode-row">
          <span class="control-label">{{ 'customer.profile.mode' | translate }}</span>
          <button
            type="button"
            class="mode-btn"
            (click)="toggleMode()"
            [attr.aria-label]="(theme.theme() === 'dark' ? 'customer.theme.switchToLight' : 'customer.theme.switchToDark') | translate"
          >
            @if (theme.theme() === 'dark') {
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                <circle cx="12" cy="12" r="4" />
                <path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41" />
              </svg>
              <span>{{ 'customer.theme.lightMode' | translate }}</span>
            } @else {
              <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
              </svg>
              <span>{{ 'customer.theme.darkMode' | translate }}</span>
            }
          </button>
        </div>
      </section>

      <section class="customer-card actions-card">
        <a routerLink="/customer/check-ins" class="check-ins-link">
          <span>{{ 'customer.nav.checkIns' | translate }}</span>
          <span aria-hidden="true">&rarr;</span>
        </a>

        <button type="button" class="logout-action" (click)="logOut()">
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />
            <polyline points="16 17 21 12 16 7" />
            <line x1="21" y1="12" x2="9" y2="12" />
          </svg>
          <span>{{ 'customer.nav.logout' | translate }}</span>
        </button>
      </section>
    </div>
  `,
  styles: `
    .profile-grid {
      display: grid;
      gap: 16px;
      max-width: 680px;
    }

    .card-head h2 {
      margin: 0 0 6px;
      font-size: 1.15rem;
      font-weight: 700;
      color: var(--c-text);
    }

    .card-head p {
      margin: 0 0 18px;
      font-size: 0.9rem;
      color: var(--c-muted);
    }

    .control-block {
      display: flex;
      flex-direction: column;
      gap: 10px;
      margin-bottom: 18px;
    }

    .control-block:last-child {
      margin-bottom: 0;
    }

    .control-label {
      font-size: 0.85rem;
      font-weight: 700;
      color: var(--c-muted);
      text-transform: uppercase;
      letter-spacing: 0.04em;
    }

    .theme-grid {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 10px;
    }

    @media (min-width: 640px) {
      .theme-grid {
        grid-template-columns: repeat(4, minmax(0, 1fr));
      }
    }

    .theme-option {
      display: inline-flex;
      align-items: center;
      gap: 10px;
      padding: 10px 12px;
      border-radius: 12px;
      border: 1px solid var(--c-border);
      background: transparent;
      color: var(--c-text);
      font-weight: 600;
      font-size: 0.92rem;
      cursor: pointer;
    }

    .theme-option:hover {
      background: var(--c-card-hover);
      box-shadow: none;
    }

    .theme-option.is-active {
      border-color: var(--c-accent);
      background: var(--c-accent-soft);
      color: var(--c-accent);
    }

    .swatch {
      width: 18px;
      height: 18px;
      border-radius: 999px;
      flex-shrink: 0;
    }

    .swatch[data-swatch='cyan'] {
      background: #22d3ee;
    }

    .swatch[data-swatch='sunset'] {
      background: #ff7a45;
    }

    .swatch[data-swatch='neon'] {
      background: #b57bff;
    }

    .swatch[data-swatch='forest'] {
      background: #3ddc97;
    }

    .mode-row {
      flex-direction: row;
      align-items: center;
      justify-content: space-between;
      padding-top: 14px;
      border-top: 1px solid var(--c-border);
    }

    .mode-btn {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      padding: 10px 14px;
      border-radius: 12px;
      border: 1px solid var(--c-border);
      background: var(--c-accent-soft);
      color: var(--c-accent);
      font-weight: 700;
      font-size: 0.9rem;
      cursor: pointer;
    }

    .mode-btn:hover {
      box-shadow: none;
      filter: brightness(1.05);
    }

    .actions-card {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
    }

    .check-ins-link {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      color: var(--c-accent);
      font-weight: 700;
      text-decoration: none;
    }

    .logout-action {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      padding: 10px 16px;
      border-radius: 12px;
      border: 1px solid var(--c-border);
      background: transparent;
      color: var(--c-danger);
      font-weight: 700;
      font-size: 0.92rem;
      cursor: pointer;
    }

    .logout-action:hover {
      background: var(--c-card-hover);
      box-shadow: none;
    }
  `
})
export class CustomerProfile {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  protected readonly theme = inject(ThemeService);
  protected readonly customerTheme = inject(CustomerThemeService);

  protected selectTheme(palette: CustomerColorTheme) {
    this.customerTheme.setTheme(palette);
  }

  protected toggleMode() {
    this.theme.toggle();
  }

  protected logOut() {
    this.auth.logout().subscribe({
      next: () => this.router.navigateByUrl('/login'),
      error: () => this.router.navigateByUrl('/login')
    });
  }
}
