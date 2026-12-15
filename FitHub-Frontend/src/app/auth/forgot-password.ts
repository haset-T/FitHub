import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';

import { AuthService } from './auth.service';

@Component({
  selector: 'app-forgot-password',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <main class="auth-page">
      <section class="panel auth-card">
        <h1>Forgot password</h1>
        <p class="subtitle">Enter your email address and we'll send you a link to reset your password.</p>

        @if (statusMessage()) {
          <p class="status-banner" role="status">{{ statusMessage() }}</p>
        }

        @if (errorMessage()) {
          <p class="error-banner" role="alert">{{ errorMessage() }}</p>
        }

        <form [formGroup]="form" (ngSubmit)="submit()" novalidate class="auth-form">
          <div class="field">
            <label for="email">Email</label>
            <input
              id="email"
              type="email"
              formControlName="email"
              autocomplete="email"
              maxlength="256"
            />
            @if (submitted() && form.controls.email.invalid) {
              <p class="field-error">Please enter a valid email address.</p>
            }
          </div>

          <button type="submit" class="btn-primary submit-btn" [disabled]="isSaving()">
            {{ isSaving() ? 'Sending...' : 'Send reset link' }}
          </button>

          <p class="back-link">
            <a routerLink="/login">Back to log in</a>
          </p>
        </form>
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

    .status-banner {
      padding: 10px 12px;
      border-radius: 8px;
      background: rgba(46, 125, 50, 0.12);
      color: var(--accent);
      font-size: 0.9rem;
      margin: 0 0 14px;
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
export class ForgotPassword {
  private readonly auth = inject(AuthService);
  private readonly fb = inject(FormBuilder);

  protected readonly isSaving = signal(false);
  protected readonly submitted = signal(false);
  protected readonly statusMessage = signal('');
  protected readonly errorMessage = signal('');

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]]
  });

  protected submit() {
    this.submitted.set(true);
    this.errorMessage.set('');
    this.statusMessage.set('');

    if (this.form.invalid) {
      return;
    }

    this.isSaving.set(true);
    const email = this.form.controls.email.value.trim();

    this.auth.forgotPassword(email).subscribe({
      next: res => {
        this.statusMessage.set(
          res.message || 'If an account with that email exists, we sent a password reset link.'
        );
        this.isSaving.set(false);
      },
      error: (response: HttpErrorResponse) => {
        if (response.status === 429) {
          this.errorMessage.set(
            response.error?.detail ?? 'Too many requests. Please try again later.'
          );
        } else {
          this.errorMessage.set(
            response.error?.detail ?? 'Something went wrong. Please try again later.'
          );
        }
        this.isSaving.set(false);
      }
    });
  }
}
