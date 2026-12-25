import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';

import { AuthService } from '../auth/auth.service';
import { ThemeService } from '../theme/theme.service';
import { CustomerDataService } from './customer-data.service';
import { CustomerColorTheme, CustomerThemeService } from './customer-theme.service';

@Component({
  selector: 'app-customer-profile',
  imports: [TranslatePipe, RouterLink, FormsModule],
  template: `
    <div class="customer-page-header reveal" style="--i: 0">
      <h1>{{ 'customer.profile.title' | translate }}</h1>
      <p>{{ 'customer.profile.subtitle' | translate }}</p>
    </div>

    <div class="profile-grid">
      <!-- Profile Picture Card -->
      <section class="customer-card reveal" style="--i: 1">
        <div class="card-head">
          <h2>{{ 'customer.profile.photoTitle' | translate }}</h2>
          <p>JPG, PNG, or WebP (max 5 MB).</p>
        </div>

        @if (photoSuccess()) {
          <div class="banner success" role="status">{{ photoSuccess() }}</div>
        }
        @if (photoError()) {
          <div class="banner error" role="alert">{{ photoError() }}</div>
        }

        <div class="photo-row">
          @if (data.profilePhotoUrl(); as photo) {
            <img class="big-avatar-img" [src]="photo" [alt]="fullName" />
          } @else {
            <span class="big-avatar" aria-hidden="true">{{ userInitial() }}</span>
          }

          <div class="photo-actions">
            <label class="upload-btn" [class.is-disabled]="uploadingPhoto()">
              <input
                type="file"
                accept="image/jpeg,image/png,image/webp"
                hidden
                [disabled]="uploadingPhoto()"
                (change)="onPhotoSelected($event)"
              />
              <span>{{ uploadingPhoto() ? 'Uploading...' : (data.profilePhotoUrl() ? 'Change photo' : 'Upload photo') }}</span>
            </label>

            @if (data.profilePhotoUrl()) {
              <button type="button" class="remove-photo-btn" [disabled]="uploadingPhoto()" (click)="removePhoto()">
                Remove
              </button>
            }
          </div>
        </div>
      </section>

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
            <label>
              <span>{{ 'customer.profile.fullName' | translate }}</span>
              <input type="text" [(ngModel)]="fullName" name="fullName" maxlength="100" required [disabled]="savingProfile()" />
            </label>

            <label>
              <span>{{ 'customer.profile.phone' | translate }}</span>
              <input type="tel" [(ngModel)]="phone" name="phone" required [disabled]="savingProfile()" />
            </label>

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

      <!-- Change Password -->
      <section class="customer-card reveal" style="--i: 2">
        <div class="card-head">
          <h2>{{ 'customer.profile.passwordTitle' | translate }}</h2>
        </div>

        @if (passwordSuccess()) {
          <div class="banner success" role="status">{{ passwordSuccess() }}</div>
        }
        @if (passwordError()) {
          <div class="banner error" role="alert">{{ passwordError() }}</div>
        }

        <form class="form-stack" (ngSubmit)="changePassword()">
          <label>
            <span>{{ 'customer.profile.currentPassword' | translate }}</span>
            <input type="password" [(ngModel)]="currentPassword" name="currentPassword" required [disabled]="savingPassword()" />
          </label>

          <label>
            <span>{{ 'customer.profile.newPassword' | translate }}</span>
            <input type="password" [(ngModel)]="newPassword" name="newPassword" required [disabled]="savingPassword()" />
          </label>

          <label>
            <span>{{ 'customer.profile.confirmPassword' | translate }}</span>
            <input type="password" [(ngModel)]="confirmPassword" name="confirmPassword" required [disabled]="savingPassword()" />
          </label>

          <button type="submit" class="primary-btn" [disabled]="savingPassword()">
            {{ 'customer.profile.changePasswordBtn' | translate }}
          </button>
        </form>
      </section>

      <!-- Appearance -->
      <section class="customer-card appearance-card reveal" style="--i: 3">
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

      <!-- Account Actions -->
      <section class="customer-card actions-card reveal" style="--i: 4">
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
    .profile-grid { display: grid; gap: 16px; max-width: 720px; }
    .card-head h2 { margin: 0 0 6px; font-size: 1.1rem; font-weight: 800; color: var(--c-text); }
    .card-head p { margin: 0 0 14px; font-size: 0.88rem; color: var(--c-muted); }
    .photo-row { display: flex; flex-wrap: wrap; align-items: center; gap: 16px; }
    .big-avatar { width: 64px; height: 64px; border-radius: 999px; display: inline-flex; align-items: center; justify-content: center; background: var(--c-accent); color: var(--c-accent-contrast); font-size: 1.5rem; font-weight: 900; flex-shrink: 0; }
    .big-avatar-img { width: 64px; height: 64px; border-radius: 999px; object-fit: cover; flex-shrink: 0; border: 2px solid var(--c-accent); }
    .photo-actions { display: flex; flex-wrap: wrap; gap: 10px; align-items: center; }
    .upload-btn { display: inline-flex; align-items: center; padding: 9px 14px; border-radius: 10px; border: 1px solid var(--c-accent); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; font-size: 0.88rem; cursor: pointer; }
    .upload-btn.is-disabled { opacity: 0.55; cursor: not-allowed; }
    .remove-photo-btn { padding: 9px 14px; border-radius: 10px; border: 1px solid var(--c-border); background: transparent; color: var(--c-danger); font-weight: 700; font-size: 0.88rem; cursor: pointer; }
    .remove-photo-btn:disabled { opacity: 0.55; cursor: not-allowed; }
    .form-stack { display: flex; flex-direction: column; gap: 12px; }
    label { display: flex; flex-direction: column; gap: 6px; font-size: 0.84rem; font-weight: 600; color: var(--c-muted); }
    input { padding: 10px 12px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-bg); color: var(--c-text); font: inherit; }
    .readonly-input { opacity: 0.65; cursor: not-allowed; }
    .primary-btn { align-self: flex-start; padding: 10px 16px; border-radius: 12px; border: 1px solid var(--c-accent); background: var(--c-accent); color: var(--c-accent-contrast); font-weight: 700; cursor: pointer; }
    .primary-btn:disabled { opacity: 0.55; cursor: not-allowed; }
    .banner { padding: 10px 12px; border-radius: 10px; margin-bottom: 12px; font-weight: 600; font-size: 0.88rem; }
    .banner.success { background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); }
    .banner.error { background: rgba(239, 68, 68, 0.14); color: var(--c-danger); border: 1px solid rgba(239, 68, 68, 0.3); }
    .error-row { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 10px; color: var(--c-danger); font-weight: 600; }
    .retry-btn { padding: 8px 14px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; cursor: pointer; }
    .skeleton-stack { display: flex; flex-direction: column; gap: 10px; }
    .skeleton { height: 14px; border-radius: 8px; background: var(--c-card-hover); }
    .w-55 { width: 55%; }
    .w-70 { width: 70%; }
    .control-block { display: flex; flex-direction: column; gap: 10px; margin-bottom: 18px; }
    .control-block:last-child { margin-bottom: 0; }
    .control-label { font-size: 0.82rem; font-weight: 700; color: var(--c-muted); text-transform: uppercase; letter-spacing: 0.04em; }
    .theme-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px; }
    @media (min-width: 640px) { .theme-grid { grid-template-columns: repeat(4, minmax(0, 1fr)); } }
    .theme-option { display: inline-flex; align-items: center; gap: 10px; padding: 10px 12px; border-radius: 12px; border: 1px solid var(--c-border); background: transparent; color: var(--c-text); font-weight: 600; font-size: 0.92rem; cursor: pointer; }
    .theme-option:hover { background: var(--c-card-hover); box-shadow: none; }
    .theme-option.is-active { border-color: var(--c-accent); background: var(--c-accent-soft); color: var(--c-accent); }
    .swatch { width: 18px; height: 18px; border-radius: 999px; flex-shrink: 0; }
    .swatch[data-swatch='cyan'] { background: #22d3ee; }
    .swatch[data-swatch='sunset'] { background: #ff7a45; }
    .swatch[data-swatch='neon'] { background: #b57bff; }
    .swatch[data-swatch='forest'] { background: #3ddc97; }
    .mode-row { flex-direction: row; align-items: center; justify-content: space-between; padding-top: 14px; border-top: 1px solid var(--c-border); }
    .mode-btn { display: inline-flex; align-items: center; gap: 8px; padding: 10px 14px; border-radius: 12px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; font-size: 0.9rem; cursor: pointer; }
    .actions-card { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; }
    .check-ins-link { display: inline-flex; align-items: center; gap: 8px; color: var(--c-accent); font-weight: 700; text-decoration: none; }
    .logout-action { display: inline-flex; align-items: center; gap: 8px; padding: 10px 16px; border-radius: 12px; border: 1px solid var(--c-border); background: transparent; color: var(--c-danger); font-weight: 700; font-size: 0.92rem; cursor: pointer; }
    .reveal { animation: fadeUp 0.4s ease both; animation-delay: calc(var(--i, 0) * 60ms); }
    @keyframes fadeUp { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: translateY(0); } }
    @media (prefers-reduced-motion: reduce) { .reveal { animation: none; } }
  `
})
export class CustomerProfile implements OnInit {
  private readonly auth = inject(AuthService);
  protected readonly data = inject(CustomerDataService);
  private readonly router = inject(Router);
  private readonly translate = inject(TranslateService);
  protected readonly theme = inject(ThemeService);
  protected readonly customerTheme = inject(CustomerThemeService);

  protected readonly uploadingPhoto = signal(false);
  protected readonly photoSuccess = signal('');
  protected readonly photoError = signal('');

  protected readonly profileLoading = signal(true);
  protected readonly profileLoadError = signal(false);
  protected readonly savingProfile = signal(false);
  protected readonly profileSuccess = signal('');
  protected readonly profileError = signal('');

  protected fullName = '';
  protected phone = '';
  protected readonly email = signal('');

  protected currentPassword = '';
  protected newPassword = '';
  protected confirmPassword = '';
  protected readonly savingPassword = signal(false);
  protected readonly passwordSuccess = signal('');
  protected readonly passwordError = signal('');

  protected readonly userInitial = computed(() => {
    const name = (this.fullName || this.auth.user()?.userName || '').trim();
    return name ? name.charAt(0).toUpperCase() : '?';
  });

  ngOnInit() {
    this.loadProfile();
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
