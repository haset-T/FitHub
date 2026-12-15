import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { AuthService } from './auth.service';

function passwordsMatchValidator(group: AbstractControl): ValidationErrors | null {
  const password = group.get('newPassword')?.value;
  const confirmPassword = group.get('confirmPassword')?.value;
  if (!password || !confirmPassword) {
    return null;
  }
  return password === confirmPassword ? null : { passwordMismatch: true };
}

@Component({
  selector: 'app-reset-password',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <main class="auth-page">
      <section class="panel auth-card">
        <h1>Reset password</h1>

        @if (!hasValidParams() || linkInvalid()) {
          <div class="error-banner" role="alert">
            {{ errorMessage() || 'This password reset link is invalid or has expired.' }}
          </div>
          <p class="back-link">
            <a routerLink="/forgot-password">Forgot password?</a>
          </p>
        } @else {
          <p class="subtitle">Enter a new password for your account.</p>

          @if (errorMessage()) {
            <p class="error-banner" role="alert">{{ errorMessage() }}</p>
          }

          <form [formGroup]="form" (ngSubmit)="submit()" novalidate class="auth-form">
            <div class="field">
              <label for="newPassword">New password</label>
              <input
                id="newPassword"
                type="password"
                formControlName="newPassword"
                autocomplete="new-password"
              />
              @if (submitted() && form.controls.newPassword.invalid) {
                <p class="field-error">Password must be at least 8 characters.</p>
              }
            </div>

            <div class="field">
              <label for="confirmPassword">Confirm password</label>
              <input
                id="confirmPassword"
                type="password"
                formControlName="confirmPassword"
                autocomplete="new-password"
              />
              @if (submitted() && (form.controls.confirmPassword.invalid || form.hasError('passwordMismatch'))) {
                <p class="field-error">Passwords do not match.</p>
              }
            </div>

            <button type="submit" class="btn-primary submit-btn" [disabled]="isSaving()">
              {{ isSaving() ? 'Resetting...' : 'Reset password' }}
            </button>
          </form>
        }
      </section>
    </main>
  `,
  styles: [`
    .auth-page {
      min-height: calc(100vh - 64px);
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 24px 16px;
    }

    .auth-card {
      width: 100%;
      max-width: 440px;
      padding: 32px;
    }

    .auth-card h1 {
      margin: 0 0 8px;
      font-size: 1.6rem;
    }

    .subtitle {
      margin: 0 0 20px;
      color: var(--text-muted);
      font-size: 0.95rem;
    }

    .auth-form {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }

    .field {
      display: flex;
      flex-direction: column;
      gap: 6px;
    }

    .field label {
      font-weight: 600;
      font-size: 0.9rem;
    }

    .field input {
      width: 100%;
      box-sizing: border-box;
      padding: 10px 12px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: var(--surface);
      color: var(--text);
      font: inherit;
    }

    .field-error {
      margin: 0;
      color: var(--danger, #c62828);
      font-size: 0.82rem;
    }

    .error-banner {
      padding: 10px 12px;
      border-radius: 8px;
      background: rgba(198, 40, 40, 0.12);
      color: var(--danger, #c62828);
      font-size: 0.9rem;
      margin: 0 0 14px;
    }

    .submit-btn {
      width: 100%;
      padding: 12px;
      font-size: 1rem;
      font-weight: 600;
    }

    .back-link {
      margin: 4px 0 0;
      text-align: center;
      font-size: 0.92rem;
    }

    .back-link a {
      color: var(--accent);
      text-decoration: none;
      font-weight: 600;
    }
  `]
})
export class ResetPassword {
  private readonly auth = inject(AuthService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);

  private readonly email = this.route.snapshot.queryParamMap.get('email')?.trim() ?? '';
  private readonly token = this.route.snapshot.queryParamMap.get('token') ?? '';

  protected readonly hasValidParams = signal(Boolean(this.email && this.token));
  protected readonly linkInvalid = signal(false);
  protected readonly isSaving = signal(false);
  protected readonly submitted = signal(false);
  protected readonly errorMessage = signal('');

  protected readonly form = this.fb.nonNullable.group(
    {
      newPassword: ['', [Validators.required, Validators.minLength(8)]],
      confirmPassword: ['', [Validators.required]]
    },
    { validators: passwordsMatchValidator }
  );

  protected submit() {
    this.submitted.set(true);
    this.errorMessage.set('');

    if (this.form.invalid || !this.hasValidParams()) {
      return;
    }

    this.isSaving.set(true);
    const { newPassword } = this.form.getRawValue();

    this.auth
      .resetPassword({
        email: this.email,
        token: this.token,
        newPassword
      })
      .subscribe({
        next: () => {
          this.router.navigate(['/login'], {
            state: { registeredMessage: 'Your password has been reset. Please log in.' }
          });
        },
        error: (response: HttpErrorResponse) => {
          const detail: string = response.error?.detail ?? '';
          if (response.status === 429) {
            this.errorMessage.set(detail || 'Too many requests. Please try again later.');
          } else if (detail.toLowerCase().includes('invalid') || detail.toLowerCase().includes('expired')) {
            this.linkInvalid.set(true);
            this.errorMessage.set(detail);
          } else {
            this.errorMessage.set(detail || 'Could not reset password. Please try again.');
          }
          this.isSaving.set(false);
        }
      });
  }
}
