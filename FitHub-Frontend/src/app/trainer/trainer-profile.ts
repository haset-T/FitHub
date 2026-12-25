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
            <h2 style="margin: 0 0 0.35rem; font-size: 1.15rem;">Photos</h2>
            <p class="client-meta" style="margin: 0 0 1rem;">
              JPG, PNG, or WebP, max 5 MB. New uploads are reviewed by an admin before customers and guests can see them. Your last approved photo stays visible until then.
            </p>

            @if (photoError()) {
              <div class="alert-banner" role="alert">{{ photoError() }}</div>
            }
            @if (photoSuccess()) {
              <div class="alert-banner success" role="status">{{ photoSuccess() }}</div>
            }

            <div style="display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: 1rem;">
              <div style="border: 1px solid var(--border-color, rgba(148,163,184,0.25)); border-radius: 0.75rem; padding: 1rem;">
                <div style="display: flex; align-items: center; justify-content: space-between; margin-bottom: 0.75rem;">
                  <strong>Profile photo</strong>
                  @if (profile()!.hasPendingPhoto) {
                    <span class="status-badge ending">Pending</span>
                  } @else if (profile()!.pendingPhotoStatus === 'Rejected') {
                    <span class="status-badge attention">Rejected</span>
                  }
                </div>
                <div style="display: flex; gap: 0.75rem; align-items: center; margin-bottom: 0.75rem;">
                  @if (profile()!.hasPendingPhoto) {
                    <img
                      [src]="pendingPreviewUrl('profile')"
                      alt="Pending profile photo"
                      style="width: 84px; height: 105px; object-fit: cover; border-radius: 0.5rem;"
                    />
                  } @else if (profile()!.photoUrl) {
                    <img
                      [src]="profile()!.photoUrl!"
                      alt="Current profile photo"
                      style="width: 84px; height: 105px; object-fit: cover; border-radius: 0.5rem;"
                    />
                  } @else {
                    <div
                      class="avatar-circle"
                      style="width: 84px; height: 105px; border-radius: 0.5rem; font-size: 1.5rem;"
                      aria-hidden="true"
                    >
                      {{ initials(profile()!.fullName) }}
                    </div>
                  }
                  <div class="client-meta">
                    Clear head-and-shoulders photo.
                    @if (profile()!.hasPendingPhoto) {
                      <div>Awaiting admin approval.</div>
                    }
                  </div>
                </div>
                <div style="display: flex; flex-wrap: wrap; gap: 0.5rem;">
                  <label class="btn" style="cursor: pointer;">
                    {{ uploadingKind() === 'profile' ? 'Uploading...' : (profile()!.photoUrl || profile()!.hasPendingPhoto ? 'Replace' : 'Upload') }}
                    <input
                      type="file"
                      accept="image/jpeg,image/png,image/webp"
                      hidden
                      [disabled]="uploadingKind() !== null"
                      (change)="onPhotoSelected($event, 'profile')"
                    />
                  </label>
                  @if (profile()!.hasPendingPhoto || profile()!.photoUrl) {
                    <button
                      type="button"
                      class="btn"
                      [disabled]="removingKind() !== null"
                      (click)="removePhoto('profile')"
                    >
                      {{ profile()!.hasPendingPhoto ? 'Cancel pending' : 'Remove' }}
                    </button>
                  }
                </div>
              </div>

              <div style="border: 1px solid var(--border-color, rgba(148,163,184,0.25)); border-radius: 0.75rem; padding: 1rem;">
                <div style="display: flex; align-items: center; justify-content: space-between; margin-bottom: 0.75rem;">
                  <strong>Fitness photo (optional)</strong>
                  @if (profile()!.hasPendingFitnessPhoto) {
                    <span class="status-badge ending">Pending</span>
                  } @else if (profile()!.pendingFitnessPhotoStatus === 'Rejected') {
                    <span class="status-badge attention">Rejected</span>
                  }
                </div>
                <div style="display: flex; gap: 0.75rem; align-items: center; margin-bottom: 0.75rem;">
                  @if (profile()!.hasPendingFitnessPhoto) {
                    <img
                      [src]="pendingPreviewUrl('fitness')"
                      alt="Pending fitness photo"
                      style="width: 84px; height: 105px; object-fit: cover; border-radius: 0.5rem;"
                    />
                  } @else if (profile()!.fitnessPhotoUrl) {
                    <img
                      [src]="profile()!.fitnessPhotoUrl!"
                      alt="Current fitness photo"
                      style="width: 84px; height: 105px; object-fit: cover; border-radius: 0.5rem;"
                    />
                  } @else {
                    <div
                      class="avatar-circle"
                      style="width: 84px; height: 105px; border-radius: 0.5rem; font-size: 0.75rem; text-align: center;"
                      aria-hidden="true"
                    >
                      None
                    </div>
                  }
                  <div class="client-meta">
                    Full body photo in training clothes.
                    @if (profile()!.hasPendingFitnessPhoto) {
                      <div>Awaiting admin approval.</div>
                    }
                  </div>
                </div>
                <div style="display: flex; flex-wrap: wrap; gap: 0.5rem;">
                  <label class="btn" style="cursor: pointer;">
                    {{ uploadingKind() === 'fitness' ? 'Uploading...' : (profile()!.fitnessPhotoUrl || profile()!.hasPendingFitnessPhoto ? 'Replace' : 'Upload') }}
                    <input
                      type="file"
                      accept="image/jpeg,image/png,image/webp"
                      hidden
                      [disabled]="uploadingKind() !== null"
                      (change)="onPhotoSelected($event, 'fitness')"
                    />
                  </label>
                  @if (profile()!.hasPendingFitnessPhoto || profile()!.fitnessPhotoUrl) {
                    <button
                      type="button"
                      class="btn"
                      [disabled]="removingKind() !== null"
                      (click)="removePhoto('fitness')"
                    >
                      {{ profile()!.hasPendingFitnessPhoto ? 'Cancel pending' : 'Remove' }}
                    </button>
                  }
                </div>
              </div>
            </div>
          </section>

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

  protected readonly uploadingKind = signal<'profile' | 'fitness' | null>(null);
  protected readonly removingKind = signal<'profile' | 'fitness' | null>(null);
  protected readonly photoError = signal('');
  protected readonly photoSuccess = signal('');
  private readonly pendingVersion = signal(Date.now());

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

    this.loadProfile();
  }

  protected pendingPreviewUrl(kind: 'profile' | 'fitness'): string {
    return `/api/trainer/profile/photo/${kind}/pending?v=${this.pendingVersion()}`;
  }

  protected initials(fullName: string): string {
    const parts = fullName.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'T';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  protected onPhotoSelected(event: Event, kind: 'profile' | 'fitness') {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;

    this.photoError.set('');
    this.photoSuccess.set('');

    if (!['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
      this.photoError.set('Only JPG, PNG, or WebP images are allowed.');
      return;
    }
    if (file.size > 5 * 1024 * 1024) {
      this.photoError.set('Photo must be 5 MB or smaller.');
      return;
    }

    this.uploadingKind.set(kind);
    this.trainerService.uploadProfilePhoto(kind, file).subscribe({
      next: () => {
        this.uploadingKind.set(null);
        this.pendingVersion.set(Date.now());
        this.photoSuccess.set('Photo uploaded and sent for admin approval.');
        this.loadProfile();
      },
      error: (err: HttpErrorResponse) => {
        this.uploadingKind.set(null);
        this.photoError.set(err.error?.detail ?? "We couldn't upload your photo.");
      }
    });
  }

  protected removePhoto(kind: 'profile' | 'fitness') {
    const p = this.profile();
    if (!p) return;

    const hasPending = kind === 'fitness' ? !!p.hasPendingFitnessPhoto : !!p.hasPendingPhoto;
    if (!hasPending) {
      const confirmed = window.confirm('Remove your approved photo? It will no longer be visible.');
      if (!confirmed) return;
    }

    this.photoError.set('');
    this.photoSuccess.set('');
    this.removingKind.set(kind);

    this.trainerService.removeProfilePhoto(kind).subscribe({
      next: res => {
        this.removingKind.set(null);
        this.photoSuccess.set(res.cancelledPendingOnly ? 'Pending photo cancelled.' : 'Approved photo removed.');
        this.loadProfile();
      },
      error: (err: HttpErrorResponse) => {
        this.removingKind.set(null);
        this.photoError.set(err.error?.detail ?? "We couldn't remove your photo.");
      }
    });
  }

  private loadProfile() {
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
