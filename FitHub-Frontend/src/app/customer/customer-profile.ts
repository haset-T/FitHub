import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { catchError, forkJoin, of } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import { ThemeService } from '../theme/theme.service';
import { CustomerDataService } from './customer-data.service';
import { CustomerColorTheme, CustomerThemeService } from './customer-theme.service';

@Component({
  selector: 'app-customer-profile',
  imports: [TranslatePipe, RouterLink, FormsModule],
  template: `
    <div class="profile-shell">
      <!-- Hero Banner -->
      <section class="profile-hero reveal" style="--i: 0">
        <div class="hero-avatar-wrap">
          <div class="hero-avatar-ring">
            @if (data.profilePhotoUrl(); as photo) {
              <img class="hero-avatar-img" [src]="photo" [alt]="fullName" />
            } @else {
              <span class="hero-avatar-initials" aria-hidden="true">{{ userInitial() }}</span>
            }

            <label
              class="camera-btn"
              [class.is-disabled]="uploadingPhoto()"
              [attr.title]="data.profilePhotoUrl() ? 'Change photo' : 'Upload photo'"
              [attr.aria-label]="data.profilePhotoUrl() ? 'Change photo' : 'Upload photo'"
            >
              <input
                type="file"
                accept="image/jpeg,image/png,image/webp"
                hidden
                [disabled]="uploadingPhoto()"
                (change)="onPhotoSelected($event)"
              />
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                <path d="M14.5 4h-5L7 7H4a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h16a2 2 0 0 0 2-2V9a2 2 0 0 0-2-2h-3l-2.5-3z" />
                <circle cx="12" cy="13" r="3" />
              </svg>
            </label>
          </div>

          @if (data.profilePhotoUrl()) {
            <button type="button" class="remove-link" [disabled]="uploadingPhoto()" (click)="removePhoto()">
              Remove
            </button>
          }
        </div>

        <div class="hero-meta">
          <span class="status-chip" [attr.data-state]="membershipState()">
            {{ membershipLabelKey() | translate }}
          </span>
          <h1>{{ displayFullName() }}</h1>
          @if (email()) {
            <p class="hero-email">{{ email() }}</p>
          }
          @if (photoSuccess()) {
            <span class="hero-feedback ok" role="status">{{ photoSuccess() }}</span>
          }
          @if (photoError()) {
            <span class="hero-feedback err" role="alert">{{ photoError() }}</span>
          }
        </div>
      </section>

      <!-- 2-Column Laptop Grid -->
      <div class="profile-grid">
        <!-- Left Column -->
        <div class="col">
          <!-- Personal Details -->
          <section class="customer-card reveal" style="--i: 1">
            <div class="card-head">
              <h2>{{ 'customer.profile.detailsTitle' | translate }}</h2>
            </div>

            @if (profileLoading()) {
              <div class="skeleton-stack" aria-busy="true">
                <div class="skeleton w-70"></div>
                <div class="skeleton w-55"></div>
              </div>
            } @else if (profileLoadError()) {
              <div class="error-row" role="alert">
                <span>{{ 'customer.profile.loadError' | translate }}</span>
                <button type="button" class="retry-btn" (click)="loadProfile()">
                  {{ 'customer.common.retry' | translate }}
                </button>
              </div>
            } @else {
              @if (profileSuccess()) {
                <div class="banner success" role="status">{{ profileSuccess() }}</div>
              }
              @if (profileError()) {
                <div class="banner error" role="alert">{{ profileError() }}</div>
              }

              <form class="form-stack" (ngSubmit)="saveProfile()">
                <div class="field-pair">
                  <label>
                    <span>{{ 'customer.profile.fullName' | translate }}</span>
                    <input type="text" [(ngModel)]="fullName" name="fullName" maxlength="100" required [disabled]="savingProfile()" />
                  </label>

                  <label>
                    <span>{{ 'customer.profile.phone' | translate }}</span>
                    <input type="tel" [(ngModel)]="phone" name="phone" required [disabled]="savingProfile()" />
                  </label>
                </div>

                <label>
                  <span>{{ 'customer.profile.email' | translate }}</span>
                  <input type="email" [value]="email()" readonly disabled class="readonly-input" />
                </label>

                <button type="submit" class="primary-btn" [disabled]="savingProfile()">
                  {{ (savingProfile() ? 'customer.profile.saving' : 'customer.profile.saveBtn') | translate }}
                </button>
              </form>
            }
          </section>

          <!-- Collapsible Change Password -->
          <section class="customer-card reveal" style="--i: 2">
            <button
              type="button"
              class="collapse-head"
              [attr.aria-expanded]="passwordExpanded()"
              (click)="passwordExpanded.set(!passwordExpanded())"
            >
              <span>{{ 'customer.profile.passwordTitle' | translate }}</span>
              <svg
                width="18"
                height="18"
                viewBox="0 0 24 24"
                fill="none"
                stroke="currentColor"
                stroke-width="2"
                class="chevron"
                [class.open]="passwordExpanded()"
                aria-hidden="true"
              >
                <path d="m6 9 6 6 6-6" />
              </svg>
            </button>

            @if (passwordExpanded()) {
              <div class="collapse-body">
                @if (passwordSuccess()) {
                  <div class="banner success" role="status">{{ passwordSuccess() }}</div>
                }
                @if (passwordError()) {
                  <div class="banner error" role="alert">{{ passwordError() }}</div>
                }

                <form class="form-stack" (ngSubmit)="changePassword()">
                  <label>
                    <span>{{ 'customer.profile.currentPassword' | translate }}</span>
                    <div class="pw-wrap">
                      <input
                        [type]="showPasswords() ? 'text' : 'password'"
                        [(ngModel)]="currentPassword"
                        name="currentPassword"
                        required
                        [disabled]="savingPassword()"
                      />
                      <button type="button" class="pw-toggle" (click)="showPasswords.set(!showPasswords())">
                        {{ showPasswords() ? 'Hide' : 'Show' }}
                      </button>
                    </div>
                  </label>

                  <label>
                    <span>{{ 'customer.profile.newPassword' | translate }}</span>
                    <input
                      [type]="showPasswords() ? 'text' : 'password'"
                      [(ngModel)]="newPassword"
                      name="newPassword"
                      required
                      [disabled]="savingPassword()"
                    />
                  </label>

                  <label>
                    <span>{{ 'customer.profile.confirmPassword' | translate }}</span>
                    <input
                      [type]="showPasswords() ? 'text' : 'password'"
                      [(ngModel)]="confirmPassword"
                      name="confirmPassword"
                      required
                      [disabled]="savingPassword()"
                    />
                  </label>

                  <button type="submit" class="primary-btn" [disabled]="savingPassword()">
                    {{ 'customer.profile.changePasswordBtn' | translate }}
                  </button>
                </form>
              </div>
            }
          </section>
        </div>

        <!-- Right Column -->
        <div class="col">
          <!-- Appearance with mini preview cards -->
          <section class="customer-card reveal" style="--i: 2">
            <div class="card-head">
              <h2>{{ 'customer.profile.appearance' | translate }}</h2>
              <p>{{ 'customer.profile.appearanceHint' | translate }}</p>
            </div>

            <div class="preview-grid" role="group" [attr.aria-label]="'customer.theme.label' | translate">
              @for (palette of customerTheme.availableThemes; track palette) {
                <button
                  type="button"
                  class="preview-card"
                  [class.is-active]="customerTheme.colorTheme() === palette"
                  [attr.data-preview]="palette"
                  [attr.aria-pressed]="customerTheme.colorTheme() === palette"
                  (click)="selectTheme(palette)"
                >
                  <div class="mini-ui" aria-hidden="true">
                    <span class="mini-bar"></span>
                    <span class="mini-dot"></span>
                  </div>
                  <span class="preview-name">{{ ('customer.theme.' + palette) | translate }}</span>
                </button>
              }
            </div>

            <div class="mode-row">
              <span class="control-label">{{ 'customer.profile.mode' | translate }}</span>
              <button
                type="button"
                class="mode-btn"
                (click)="toggleMode()"
                [attr.aria-label]="(theme.theme() === 'dark' ? 'customer.theme.switchToLight' : 'customer.theme.switchToDark') | translate"
              >
                @if (theme.theme() === 'dark') {
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                    <circle cx="12" cy="12" r="4" />
                    <path d="M12 2v2M12 20v2M4.93 4.93l1.41 1.41M17.66 17.66l1.41 1.41M2 12h2M20 12h2M6.34 17.66l-1.41 1.41M19.07 4.93l-1.41 1.41" />
                  </svg>
                  <span>{{ 'customer.theme.lightMode' | translate }}</span>
                } @else {
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                    <path d="M21 12.79A9 9 0 1 1 11.21 3 7 7 0 0 0 21 12.79z" />
                  </svg>
                  <span>{{ 'customer.theme.darkMode' | translate }}</span>
                }
              </button>
            </div>
          </section>

          <!-- Check-in History Tile -->
          <a routerLink="/customer/check-ins" class="customer-card history-tile reveal" style="--i: 3">
            <div>
              <strong>{{ 'customer.nav.checkIns' | translate }}</strong>
              <span>{{ 'customer.checkIns.subtitle' | translate }}</span>
            </div>
            <span class="tile-arrow" aria-hidden="true">&rarr;</span>
          </a>

          <!-- Log Out -->
          <button type="button" class="customer-card logout-tile reveal" style="--i: 4" (click)="logOut()">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
              <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />
              <polyline points="16 17 21 12 16 7" />
              <line x1="21" y1="12" x2="9" y2="12" />
            </svg>
            <span>{{ 'customer.nav.logout' | translate }}</span>
          </button>
        </div>
      </div>
    </div>
  `,
  styles: `
    .profile-shell { display: flex; flex-direction: column; gap: 18px; width: 100%; }

    /* Hero Banner */
    .profile-hero {
      display: flex;
      flex-direction: column;
      align-items: center;
      text-align: center;
      gap: 16px;
      padding: 28px 24px;
      border-radius: 22px;
      background: linear-gradient(135deg, var(--c-accent) 0%, color-mix(in srgb, var(--c-accent) 55%, var(--c-card)) 100%);
      color: var(--c-accent-contrast);
      box-shadow: 0 12px 32px -18px var(--c-glow);
    }

    @media (min-width: 640px) {
      .profile-hero { flex-direction: row; text-align: left; gap: 24px; padding: 30px 28px; }
    }

    .hero-avatar-wrap { display: flex; flex-direction: column; align-items: center; gap: 6px; flex-shrink: 0; }
    .hero-avatar-ring { position: relative; width: 92px; height: 92px; }
    .hero-avatar-img, .hero-avatar-initials {
      width: 92px; height: 92px; border-radius: 999px;
      border: 3px solid rgba(255, 255, 255, 0.75);
      object-fit: cover;
      display: inline-flex; align-items: center; justify-content: center;
      background: var(--c-card); color: var(--c-accent);
      font-size: 2rem; font-weight: 900;
    }

    .camera-btn {
      position: absolute; right: 0; bottom: 0;
      width: 32px; height: 32px; border-radius: 999px;
      display: inline-flex; align-items: center; justify-content: center;
      background: var(--c-card); color: var(--c-text);
      border: 2px solid var(--c-accent);
      cursor: pointer;
    }
    .camera-btn.is-disabled { opacity: 0.6; cursor: not-allowed; }

    .remove-link {
      padding: 2px 6px; border: none; background: transparent;
      color: var(--c-accent-contrast); opacity: 0.85;
      font-size: 0.78rem; font-weight: 700; text-decoration: underline; cursor: pointer;
    }
    .remove-link:hover { opacity: 1; box-shadow: none; }

    .hero-meta { display: flex; flex-direction: column; gap: 6px; align-items: center; min-width: 0; }
    @media (min-width: 640px) { .hero-meta { align-items: flex-start; } }
    .hero-meta h1 { margin: 0; font-size: clamp(1.5rem, 3vw, 2rem); font-weight: 900; line-height: 1.15; }
    .hero-email { margin: 0; font-size: 0.92rem; opacity: 0.9; }
    .status-chip {
      padding: 3px 10px; border-radius: 999px;
      font-size: 0.72rem; font-weight: 800; text-transform: uppercase; letter-spacing: 0.05em;
      background: rgba(0, 0, 0, 0.22); color: var(--c-accent-contrast);
    }
    .hero-feedback { font-size: 0.82rem; font-weight: 700; padding: 3px 9px; border-radius: 8px; background: rgba(0, 0, 0, 0.24); }

    /* Two-column laptop grid using full width */
    .profile-grid { display: grid; grid-template-columns: 1fr; gap: 16px; width: 100%; }
    @media (min-width: 960px) {
      .profile-grid { grid-template-columns: minmax(0, 1.2fr) minmax(0, 1fr); align-items: start; }
    }
    .col { display: flex; flex-direction: column; gap: 16px; min-width: 0; }

    .card-head h2 { margin: 0 0 6px; font-size: 1.08rem; font-weight: 800; color: var(--c-text); }
    .card-head p { margin: 0 0 14px; font-size: 0.86rem; color: var(--c-muted); }

    .form-stack { display: flex; flex-direction: column; gap: 12px; }
    .field-pair { display: grid; grid-template-columns: 1fr; gap: 12px; }
    @media (min-width: 560px) { .field-pair { grid-template-columns: 1fr 1fr; } }

    label { display: flex; flex-direction: column; gap: 6px; font-size: 0.82rem; font-weight: 600; color: var(--c-muted); }
    input { padding: 10px 12px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-bg); color: var(--c-text); font: inherit; width: 100%; }
    .readonly-input { opacity: 0.65; cursor: not-allowed; }
    .pw-wrap { display: flex; gap: 8px; align-items: center; }
    .pw-toggle { padding: 9px 12px; border-radius: 10px; border: 1px solid var(--c-border); background: transparent; color: var(--c-accent); font-weight: 700; font-size: 0.82rem; cursor: pointer; flex-shrink: 0; }
    .pw-toggle:hover { box-shadow: none; background: var(--c-card-hover); }

    .primary-btn { align-self: flex-start; padding: 10px 16px; border-radius: 12px; border: 1px solid var(--c-accent); background: var(--c-accent); color: var(--c-accent-contrast); font-weight: 700; cursor: pointer; }
    .primary-btn:disabled { opacity: 0.55; cursor: not-allowed; }

    /* Collapsible Change Password */
    .collapse-head {
      width: 100%; display: flex; align-items: center; justify-content: space-between;
      padding: 0; border: none; background: transparent; color: var(--c-text);
      font-size: 1.05rem; font-weight: 800; cursor: pointer;
    }
    .collapse-head:hover { box-shadow: none; }
    .chevron { transition: transform 0.2s ease; color: var(--c-muted); }
    .chevron.open { transform: rotate(180deg); }
    .collapse-body { margin-top: 14px; padding-top: 14px; border-top: 1px solid var(--c-border); }

    /* Mini Theme Preview Cards */
    .preview-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px; margin-bottom: 16px; }
    .preview-card {
      display: flex; flex-direction: column; gap: 8px; padding: 10px;
      border-radius: 12px; border: 2px solid var(--c-border);
      background: transparent; color: var(--c-text); cursor: pointer; text-align: left;
    }
    .preview-card:hover { box-shadow: none; transform: translateY(-1px); }
    .preview-card.is-active { border-color: var(--c-accent); background: var(--c-accent-soft); }
    .mini-ui { height: 34px; border-radius: 8px; display: flex; align-items: center; justify-content: space-between; padding: 0 10px; }
    .mini-bar { width: 52%; height: 6px; border-radius: 999px; opacity: 0.85; }
    .mini-dot { width: 12px; height: 12px; border-radius: 999px; }
    .preview-name { font-size: 0.84rem; font-weight: 700; }

    .preview-card[data-preview='cyan'] .mini-ui { background: #0b1418; }
    .preview-card[data-preview='cyan'] .mini-bar, .preview-card[data-preview='cyan'] .mini-dot { background: #22d3ee; }
    .preview-card[data-preview='sunset'] .mini-ui { background: #1c1014; }
    .preview-card[data-preview='sunset'] .mini-bar, .preview-card[data-preview='sunset'] .mini-dot { background: #ff7a45; }
    .preview-card[data-preview='neon'] .mini-ui { background: #120f24; }
    .preview-card[data-preview='neon'] .mini-bar, .preview-card[data-preview='neon'] .mini-dot { background: #b57bff; }
    .preview-card[data-preview='forest'] .mini-ui { background: #0c1712; }
    .preview-card[data-preview='forest'] .mini-bar, .preview-card[data-preview='forest'] .mini-dot { background: #3ddc97; }

    .mode-row { display: flex; align-items: center; justify-content: space-between; padding-top: 14px; border-top: 1px solid var(--c-border); }
    .control-label { font-size: 0.82rem; font-weight: 700; color: var(--c-muted); text-transform: uppercase; letter-spacing: 0.04em; }
    .mode-btn { display: inline-flex; align-items: center; gap: 8px; padding: 9px 14px; border-radius: 12px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; font-size: 0.88rem; cursor: pointer; }

    /* History & Logout tiles */
    .history-tile {
      display: flex; align-items: center; justify-content: space-between; gap: 12px;
      text-decoration: none; color: var(--c-text);
      transition: transform 0.15s ease, border-color 0.15s ease, background-color 0.15s ease;
    }
    .history-tile:hover { border-color: var(--c-accent); background: var(--c-card-hover); transform: translateY(-1px); }
    .history-tile strong { display: block; font-size: 1rem; margin-bottom: 2px; }
    .history-tile span { font-size: 0.82rem; color: var(--c-muted); }
    .tile-arrow { font-size: 1.2rem; font-weight: 800; color: var(--c-accent); }

    .logout-tile {
      display: inline-flex; align-items: center; justify-content: center; gap: 8px;
      width: 100%; color: var(--c-danger); font-weight: 800; font-size: 0.95rem; cursor: pointer;
    }
    .logout-tile:hover { background: var(--c-card-hover); box-shadow: none; }

    .banner { padding: 10px 12px; border-radius: 10px; margin-bottom: 12px; font-weight: 600; font-size: 0.88rem; }
    .banner.success { background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); }
    .banner.error { background: rgba(239, 68, 68, 0.14); color: var(--c-danger); border: 1px solid rgba(239, 68, 68, 0.3); }
    .error-row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 10px; color: var(--c-danger); font-weight: 600; }
    .retry-btn { padding: 8px 14px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; cursor: pointer; }
    .skeleton-stack { display: flex; flex-direction: column; gap: 10px; }
    .skeleton { height: 14px; border-radius: 8px; background: var(--c-card-hover); }
    .w-55 { width: 55%; }
    .w-70 { width: 70%; }

    .reveal { animation: fadeUp 0.42s cubic-bezier(0.22, 1, 0.36, 1) both; animation-delay: calc(var(--i, 0) * 60ms); }
    @keyframes fadeUp { from { opacity: 0; transform: translateY(12px); } to { opacity: 1; transform: translateY(0); } }
    @media (prefers-reduced-motion: reduce) { .reveal { animation: none; } .chevron, .history-tile { transition: none; } }
  `
})
export class CustomerProfile implements OnInit {
  private readonly auth = inject(AuthService);
  protected readonly data = inject(CustomerDataService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly theme = inject(ThemeService);
  protected readonly customerTheme = inject(CustomerThemeService);

  protected readonly profileLoading = signal(true);
  protected readonly profileLoadError = signal(false);
  protected readonly savingProfile = signal(false);
  protected readonly profileSuccess = signal('');
  protected readonly profileError = signal('');

  protected readonly uploadingPhoto = signal(false);
  protected readonly photoSuccess = signal('');
  protected readonly photoError = signal('');

  protected readonly passwordExpanded = signal(false);
  protected readonly showPasswords = signal(false);

  protected fullName = '';
  protected phone = '';
  protected readonly email = signal('');

  protected currentPassword = '';
  protected newPassword = '';
  protected confirmPassword = '';
  protected readonly savingPassword = signal(false);
  protected readonly passwordSuccess = signal('');
  protected readonly passwordError = signal('');

  protected readonly membershipState = signal<'active' | 'frozen' | 'upcoming' | 'expired' | 'none'>('none');

  protected readonly membershipLabelKey = computed(() => {
    switch (this.membershipState()) {
      case 'frozen': return 'customer.home.statusFrozen';
      case 'active': return 'customer.home.statusActive';
      case 'upcoming': return 'customer.home.statusUpcoming';
      case 'expired': return 'customer.home.statusExpired';
      default: return 'customer.home.statusNone';
    }
  });

  protected readonly displayFullName = computed(
    () => this.fullName.trim() || this.data.profileFullName() || this.auth.user()?.userName || ''
  );

  protected readonly userInitial = computed(() => {
    const name = this.displayFullName().trim();
    return name ? name.charAt(0).toUpperCase() : '?';
  });

  ngOnInit() {
    this.loadProfile();
    this.loadMembershipStatus();
  }

  protected loadProfile() {
    this.profileLoading.set(true);
    this.profileLoadError.set(false);
    this.data.getMyProfile().subscribe({
      next: p => {
        this.fullName = p.fullName;
        this.phone = p.phone;
        this.email.set(p.email);
        this.profileLoading.set(false);
      },
      error: () => {
        this.profileLoadError.set(true);
        this.profileLoading.set(false);
      }
    });
  }

  private loadMembershipStatus() {
    forkJoin({
      memberships: this.data.getMyMemberships().pipe(catchError(() => of([]))),
      freeze: this.data.getMyFreeze().pipe(catchError(() => of(null)))
    }).subscribe(({ memberships, freeze }) => {
      const active = memberships.find(m => m.daysLeft !== null && m.daysLeft >= 0 && m.daysUntilStart === null);
      if (active) {
        this.membershipState.set(freeze?.isFrozen ? 'frozen' : 'active');
        return;
      }
      if (memberships.some(m => m.daysUntilStart !== null && m.daysUntilStart > 0)) {
        this.membershipState.set('upcoming');
        return;
      }
      this.membershipState.set(memberships.length > 0 ? 'expired' : 'none');
    });
  }

  protected saveProfile() {
    if (this.savingProfile()) return;
    this.savingProfile.set(true);
    this.profileSuccess.set('');
    this.profileError.set('');

    this.data.updateMyProfile({ fullName: this.fullName, phone: this.phone }).subscribe({
      next: updated => {
        this.fullName = updated.fullName;
        this.phone = updated.phone;
        this.savingProfile.set(false);
        this.profileSuccess.set(this.translate.instant('customer.profile.savedSuccess'));
      },
      error: (err: HttpErrorResponse) => {
        this.savingProfile.set(false);
        this.profileError.set(err.error?.detail ?? 'Could not update your profile.');
      }
    });
  }

  protected changePassword() {
    if (this.savingPassword()) return;
    this.savingPassword.set(true);
    this.passwordSuccess.set('');
    this.passwordError.set('');

    this.data
      .changeMyPassword({
        currentPassword: this.currentPassword,
        newPassword: this.newPassword,
        confirmPassword: this.confirmPassword
      })
      .subscribe({
        next: () => {
          this.currentPassword = '';
          this.newPassword = '';
          this.confirmPassword = '';
          this.savingPassword.set(false);
          this.passwordSuccess.set(this.translate.instant('customer.profile.passwordSuccess'));
        },
        error: (err: HttpErrorResponse) => {
          this.savingPassword.set(false);
          this.passwordError.set(err.error?.detail ?? 'Could not change your password.');
        }
      });
  }

  protected onPhotoSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || this.uploadingPhoto()) return;

    if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
      this.photoError.set('Only JPG, PNG, and WebP images are allowed.');
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      this.photoError.set('Photo must be 5 MB or smaller.');
      return;
    }

    this.uploadingPhoto.set(true);
    this.photoSuccess.set('');
    this.photoError.set('');

    this.data.uploadMyPhoto(file).subscribe({
      next: () => {
        this.uploadingPhoto.set(false);
        this.photoSuccess.set('Profile photo updated.');
      },
      error: (err: HttpErrorResponse) => {
        this.uploadingPhoto.set(false);
        this.photoError.set(err.error?.detail ?? 'Could not upload photo.');
      }
    });
  }

  protected removePhoto() {
    if (this.uploadingPhoto()) return;
    this.uploadingPhoto.set(true);
    this.photoSuccess.set('');
    this.photoError.set('');

    this.data.deleteMyPhoto().subscribe({
      next: () => {
        this.uploadingPhoto.set(false);
        this.photoSuccess.set('Profile photo removed.');
      },
      error: (err: HttpErrorResponse) => {
        this.uploadingPhoto.set(false);
        this.photoError.set(err.error?.detail ?? 'Could not remove photo.');
      }
    });
  }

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
