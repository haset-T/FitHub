import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';

import { TrainerPortalProfileDto, TrainerService } from './trainer.service';

@Component({
  selector: 'app-trainer-profile',
  imports: [ReactiveFormsModule],
  styleUrl: './trainer-shared.css',
  template: `
    <div class="trainer-page">
      <header class="page-header">
        <div>
          <h1 class="page-title">My Profile</h1>
          <p class="page-subtitle">Your trainer details are read-only. Update your password below.</p>
        </div>
      </header>

      @if (loading()) {
        <div class="skeleton" style="margin-bottom: 1rem;"></div>
        <div class="skeleton"></div>
      } @else {
        @if (mustChangeNotice()) {
          <div class="alert-banner" role="alert">Please change your temporary password before accessing your dashboard.</div>
        } @else if (error()) {
          <div class="alert-banner" role="alert">{{ error() }}</div>
        }

        @if (profile()) {
          <section class="surface-card" style="margin-bottom: 1.25rem;">
            <h2 style="margin: 0 0 1rem; font-size: 1.15rem;">Profile details</h2>
            <div class="list-stack">
              <div class="list-row">
                <span class="client-meta">Full name</span>
                <strong>{{ profile()!.fullName }}</strong>
              </div>
              <div class="list-row">
                <span class="client-meta">Specialty</span>
                <strong>{{ profile()!.specialty || '—' }}</strong>
              </div>
              <div class="list-row">
                <span class="client-meta">Email</span>
                <strong>{{ profile()!.email }}</strong>
              </div>
              <div class="list-row">
                <span class="client-meta">Phone</span>
                <strong>{{ profile()!.phoneNumber || '—' }}</strong>
              </div>
              <div class="list-row">
                <span class="client-meta">Experience</span>
                <strong>{{ profile()!.yearsOfExperience }} years</strong>
              </div>
            </div>
          </section>
        }

        <section class="surface-card">
          <h2 style="margin: 0 0 0.75rem; font-size: 1.15rem;">Change password</h2>

          @if (pwSuccess()) {
            <div class="alert-banner success" role="status">{{ pwSuccess() }}</div>
          }
          @if (pwError()) {
            <div class="alert-banner" role="alert">{{ pwError() }}</div>
          }

          <form [formGroup]="passwordForm" (ngSubmit)="submitPassword()" class="list-stack" style="max-width: 440px;">
            <label>
              <div class="client-meta" style="margin-bottom: 0.35rem;">Current password</div>
              <div class="password-input">
                <input
                  class="form-input"
                  [type]="showCurrentPassword() ? 'text' : 'password'"
                  formControlName="currentPassword"
                  autocomplete="current-password"
                />
                <button
                  type="button"
                  class="toggle-password"
                  (click)="showCurrentPassword.set(!showCurrentPassword())"
                  [attr.aria-label]="showCurrentPassword() ? 'Hide password' : 'Show password'"
                >
                  @if (showCurrentPassword()) {
                    <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                      <path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94" />
                      <path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19" />
                      <line x1="1" y1="1" x2="23" y2="23" />
                    </svg>
                  } @else {
                    <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                      <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z" />
                      <circle cx="12" cy="12" r="3" />
                    </svg>
                  }
                </button>
              </div>
            </label>

            <label>
              <div class="client-meta" style="margin-bottom: 0.35rem;">New password</div>
              <div class="password-input">
                <input
                  class="form-input"
                  [type]="showNewPassword() ? 'text' : 'password'"
                  formControlName="newPassword"
                  autocomplete="new-password"
                />
                <button
                  type="button"
                  class="toggle-password"
                  (click)="showNewPassword.set(!showNewPassword())"
                  [attr.aria-label]="showNewPassword() ? 'Hide password' : 'Show password'"
                >
                  @if (showNewPassword()) {
                    <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                      <path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94" />
                      <path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19" />
                      <line x1="1" y1="1" x2="23" y2="23" />
                    </svg>
                  } @else {
                    <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                      <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z" />
                      <circle cx="12" cy="12" r="3" />
                    </svg>
                  }
                </button>
              </div>
            </label>

            <label>
              <div class="client-meta" style="margin-bottom: 0.35rem;">Confirm new password</div>
              <div class="password-input">
                <input
                  class="form-input"
                  [type]="showConfirmPassword() ? 'text' : 'password'"
                  formControlName="confirmPassword"
                  autocomplete="new-password"
                />
                <button
                  type="button"
                  class="toggle-password"
                  (click)="showConfirmPassword.set(!showConfirmPassword())"
                  [attr.aria-label]="showConfirmPassword() ? 'Hide password' : 'Show password'"
                >
                  @if (showConfirmPassword()) {
                    <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                      <path d="M17.94 17.94A10.07 10.07 0 0 1 12 20c-7 0-11-8-11-8a18.45 18.45 0 0 1 5.06-5.94" />
                      <path d="M9.9 4.24A9.12 9.12 0 0 1 12 4c7 0 11 8 11 8a18.5 18.5 0 0 1-2.16 3.19" />
                      <line x1="1" y1="1" x2="23" y2="23" />
                    </svg>
                  } @else {
                    <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                      <path d="M1 12s4-8 11-8 11 8 11 8-4 8-11 8-11-8-11-8z" />
                      <circle cx="12" cy="12" r="3" />
                    </svg>
                  }
                </button>
              </div>
            </label>

            <div>
              <button type="submit" class="btn btn-primary" [disabled]="savingPw()">
                {{ savingPw() ? 'Updating...' : 'Update password' }}
              </button>
            </div>
          </form>
        </section>
      }
    </div>
  `
})
export class TrainerProfile implements OnInit {
  private readonly trainerService = inject(TrainerService);
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly mustChangeNotice = signal(false);
  protected readonly profile = signal<TrainerPortalProfileDto | null>(null);

  protected readonly showCurrentPassword = signal(false);
  protected readonly showNewPassword = signal(false);
  protected readonly showConfirmPassword = signal(false);

  protected readonly savingPw = signal(false);
  protected readonly pwError = signal('');
  protected readonly pwSuccess = signal('');

  protected readonly passwordForm = this.fb.nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', Validators.required],
    confirmPassword: ['', Validators.required]
  });

  ngOnInit() {
    if (this.route.snapshot.queryParamMap.get('mustChange') === '1') {
      this.mustChangeNotice.set(true);
      this.loading.set(false);
      return;
    }

    this.trainerService.getProfile().subscribe({
      next: data => {
        this.profile.set(data);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        if (err.status === 403) {
          this.mustChangeNotice.set(true);
        } else {
          this.error.set(err.error?.detail ?? "We couldn't load your profile.");
        }
        this.loading.set(false);
      }
    });
  }

  submitPassword() {
    this.pwError.set('');
    this.pwSuccess.set('');

    if (this.passwordForm.invalid) {
      this.pwError.set('Please fill in all password fields.');
      return;
    }

    const value = this.passwordForm.getRawValue();
    if (value.newPassword !== value.confirmPassword) {
      this.pwError.set('Passwords do not match.');
      return;
    }

    this.savingPw.set(true);
    this.trainerService.changePassword(value).subscribe({
      next: res => {
        this.savingPw.set(false);
        this.pwSuccess.set(res.message || 'Your password has been changed.');
        this.passwordForm.reset();
        if (this.mustChangeNotice()) {
          this.router.navigateByUrl('/trainer/dashboard');
        }
      },
      error: (err: HttpErrorResponse) => {
        const errors = err.error?.errors as Record<string, string> | undefined;
        const firstFieldError = errors ? Object.values(errors)[0] : undefined;
        this.pwError.set(firstFieldError ?? err.error?.detail ?? "We couldn't change your password.");
        this.savingPw.set(false);
      }
    });
  }
}
