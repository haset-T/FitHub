import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from './auth.service';

function noAtSymbolValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value as string;
  if (!value) {
    return null;
  }
  return value.includes('@') ? { containsAt: true } : null;
}

function passwordStrengthValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value as string;
  if (!value) {
    return null;
  }

  const errors: ValidationErrors = {};
  if (value.length < 8) {
    errors['minLength'] = true;
  }
  if (!/[A-Z]/.test(value)) {
    errors['uppercase'] = true;
  }
  if (!/[a-z]/.test(value)) {
    errors['lowercase'] = true;
  }
  if (!/[0-9]/.test(value)) {
    errors['digit'] = true;
  }
  if (!/[^A-Za-z0-9]/.test(value)) {
    errors['symbol'] = true;
  }

  return Object.keys(errors).length > 0 ? errors : null;
}

function passwordsMatchValidator(group: AbstractControl): ValidationErrors | null {
  const password = group.get('password')?.value;
  const confirmPassword = group.get('confirmPassword')?.value;
  if (!password || !confirmPassword) {
    return null;
  }
  return password === confirmPassword ? null : { passwordMismatch: true };
}

@Component({
  selector: 'app-register',
  imports: [ReactiveFormsModule, RouterLink],
  template: `
    <main class="register-page">
      <div class="register-shell panel">
        <aside class="register-hero" aria-label="Welcome to FitHubEthiopia">
          <img src="/hero.jpg" alt="FitHubEthiopia gym floor" class="hero-image" />
          <div class="hero-overlay">
            <p class="hero-eyebrow">FitHubEthiopia</p>
            <h2>Train with purpose.</h2>
            <p class="hero-copy">
              Create your member account to explore plans, track your membership, and stay connected.
            </p>
          </div>
        </aside>

        <section class="register-card">
          <header class="register-header">
            <h1>Create your account</h1>
            <p class="subtitle">Join FitHubEthiopia to manage your membership and plans.</p>
          </header>

          <form [formGroup]="form" (ngSubmit)="register()" novalidate class="register-form">
            @if (errorMessage()) {
              <div class="error-banner" role="alert">
                {{ errorMessage() }}
              </div>
            }

            <fieldset class="field-group">
              <legend>Your details</legend>
              <div class="field-grid">
                <div class="field">
                  <label for="fullName">Full name</label>
                  <input
                    id="fullName"
                    type="text"
                    formControlName="fullName"
                    autocomplete="name"
                    maxlength="100"
                    [attr.aria-invalid]="showError('fullName')"
                  />
                  @if (showError('fullName')) {
                    <p class="field-error">
                      @if (form.controls.fullName.hasError('required')) {
                        Please enter your full name.
                      } @else if (form.controls.fullName.hasError('maxlength')) {
                        Full name can be at most 100 characters.
                      }
                    </p>
                  }
                </div>

                <div class="field">
                  <label for="phone">Phone number</label>
                  <input
                    id="phone"
                    type="tel"
                    formControlName="phone"
                    autocomplete="tel"
                    maxlength="30"
                    placeholder="09XXXXXXXX"
                    [attr.aria-invalid]="showError('phone')"
                  />
                  @if (showError('phone')) {
                    <p class="field-error">
                      @if (form.controls.phone.hasError('required')) {
                        Please enter a phone number.
                      } @else if (form.controls.phone.hasError('maxlength')) {
                        Phone number can be at most 30 characters.
                      }
                    </p>
                  }
                </div>

                <div class="field">
                  <label for="email">Email</label>
                  <input
                    id="email"
                    type="email"
                    formControlName="email"
                    autocomplete="email"
                    maxlength="256"
                    [attr.aria-invalid]="showError('email')"
                  />
                  @if (showError('email')) {
                    <p class="field-error">
                      @if (form.controls.email.hasError('required')) {
                        Please enter your email address.
                      } @else if (form.controls.email.hasError('email')) {
                        Please enter a valid email address.
                      } @else if (form.controls.email.hasError('maxlength')) {
                        Email can be at most 256 characters.
                      }
                    </p>
                  }
                </div>
              </div>
            </fieldset>

            <fieldset class="field-group">
              <legend>Your login</legend>
              <div class="field-grid">
                <div class="field">
                  <label for="userName">Username</label>
                  <input
                    id="userName"
                    type="text"
                    formControlName="userName"
                    autocomplete="username"
                    maxlength="50"
                    [attr.aria-invalid]="showError('userName')"
                  />
                  @if (showError('userName')) {
                    <p class="field-error">
                      @if (form.controls.userName.hasError('required')) {
                        Please enter a username.
                      } @else if (form.controls.userName.hasError('containsAt')) {
                        Username cannot contain &#64;.
                      } @else if (form.controls.userName.hasError('maxlength')) {
                        Username can be at most 50 characters.
                      }
                    </p>
                  }
                </div>

                <div class="field">
                  <label for="password">Password</label>
                  <div class="password-input">
                    <input
                      id="password"
                      [type]="showPassword() ? 'text' : 'password'"
                      formControlName="password"
                      autocomplete="new-password"
                      [attr.aria-invalid]="showError('password')"
                    />
                    <button
                      type="button"
                      class="toggle-password"
                      (click)="togglePassword()"
                      [attr.aria-label]="showPassword() ? 'Hide password' : 'Show password'"
                    >
                      {{ showPassword() ? 'Hide' : 'Show' }}
                    </button>
                  </div>
                  @if (showError('password') && form.controls.password.hasError('required')) {
                    <p class="field-error">Please enter a password.</p>
                  }
                </div>

                <div class="field">
                  <label for="confirmPassword">Confirm password</label>
                  <input
                    id="confirmPassword"
                    [type]="showPassword() ? 'text' : 'password'"
                    formControlName="confirmPassword"
                    autocomplete="new-password"
                    [attr.aria-invalid]="showConfirmError()"
                  />
                  @if (showConfirmError()) {
                    <p class="field-error">
                      @if (form.controls.confirmPassword.hasError('required')) {
                        Please confirm your password.
                      } @else if (form.hasError('passwordMismatch')) {
                        Passwords do not match.
                      }
                    </p>
                  }
                </div>
              </div>

              <ul class="password-rules" aria-label="Password requirements">
                <li [class.met]="hasMinLength()">
                  <span class="tick" aria-hidden="true">{{ hasMinLength() ? '✓' : '○' }}</span>
                  8+ characters
                </li>
                <li [class.met]="hasUppercase()">
                  <span class="tick" aria-hidden="true">{{ hasUppercase() ? '✓' : '○' }}</span>
                  Uppercase
                </li>
                <li [class.met]="hasLowercase()">
                  <span class="tick" aria-hidden="true">{{ hasLowercase() ? '✓' : '○' }}</span>
                  Lowercase
                </li>
                <li [class.met]="hasDigit()">
                  <span class="tick" aria-hidden="true">{{ hasDigit() ? '✓' : '○' }}</span>
                  Number
                </li>
                <li [class.met]="hasSymbol()">
                  <span class="tick" aria-hidden="true">{{ hasSymbol() ? '✓' : '○' }}</span>
                  Symbol
                </li>
              </ul>
            </fieldset>

            <button type="submit" class="btn-primary submit-btn" [disabled]="isSaving()">
              {{ isSaving() ? 'Creating account...' : 'Create account' }}
            </button>

            <p class="login-link">
              Already have an account?
              <a routerLink="/login" class="secondary-link">Log in</a>
            </p>
          </form>
        </section>
      </div>
    </main>
  `,
  styles: [`
    .register-page {
      min-height: calc(100vh - 64px);
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 24px 16px;
    }

    .register-shell {
      width: 100%;
      max-width: 1040px;
      display: grid;
      grid-template-columns: 1fr 1.15fr;
      overflow: hidden;
      padding: 0;
    }

    .register-hero {
      position: relative;
      min-height: 540px;
      background: #111;
    }

    .hero-image {
      width: 100%;
      height: 100%;
      object-fit: cover;
      display: block;
    }

    .hero-overlay {
      position: absolute;
      inset: 0;
      display: flex;
      flex-direction: column;
      justify-content: flex-end;
      padding: 32px;
      background: linear-gradient(180deg, rgba(0, 0, 0, 0.12) 0%, rgba(0, 0, 0, 0.78) 100%);
      color: #fff;
    }

    .hero-eyebrow {
      margin: 0 0 6px;
      font-size: 0.85rem;
      font-weight: 700;
      letter-spacing: 0.08em;
      text-transform: uppercase;
      opacity: 0.9;
    }

    .hero-overlay h2 {
      margin: 0 0 8px;
      font-size: 1.75rem;
      line-height: 1.2;
    }

    .hero-copy {
      margin: 0;
      font-size: 0.95rem;
      line-height: 1.5;
      opacity: 0.9;
    }

    .register-card {
      padding: 32px;
    }

    .register-header h1 {
      margin: 0 0 6px;
      font-size: 1.65rem;
    }

    .subtitle {
      margin: 0 0 20px;
      color: var(--text-muted);
      font-size: 0.95rem;
    }

    .register-form {
      display: flex;
      flex-direction: column;
      gap: 18px;
    }

    .field-group {
      border: 0;
      padding: 0;
      margin: 0;
    }

    .field-group legend {
      font-size: 0.9rem;
      font-weight: 700;
      color: var(--text-muted);
      margin-bottom: 10px;
      text-transform: uppercase;
      letter-spacing: 0.04em;
    }

    .field-grid {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 12px 14px;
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

    .password-input {
      position: relative;
      display: flex;
      align-items: center;
    }

    .password-input input {
      padding-right: 60px;
    }

    .toggle-password {
      position: absolute;
      right: 8px;
      background: transparent;
      border: 0;
      color: var(--accent);
      font-weight: 600;
      font-size: 0.85rem;
      cursor: pointer;
      padding: 4px 6px;
    }

    .password-rules {
      list-style: none;
      padding: 0;
      margin: 10px 0 0;
      display: flex;
      flex-wrap: wrap;
      gap: 6px 14px;
      font-size: 0.82rem;
      color: var(--text-muted);
    }

    .password-rules li {
      display: inline-flex;
      align-items: center;
      gap: 4px;
    }

    .password-rules li.met {
      color: var(--accent);
      font-weight: 600;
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
    }

    .submit-btn {
      width: 100%;
      padding: 12px;
      font-size: 1rem;
      font-weight: 600;
    }

    .login-link {
      margin: 4px 0 0;
      text-align: center;
      font-size: 0.92rem;
      color: var(--text-muted);
    }

    .secondary-link {
      color: var(--accent);
      text-decoration: none;
      font-weight: 600;
    }

    @media (max-width: 900px) {
      .register-shell {
        grid-template-columns: 1fr;
        max-width: 560px;
      }

      .register-hero {
        display: none;
      }
    }

    @media (max-width: 560px) {
      .field-grid {
        grid-template-columns: 1fr;
      }

      .register-card {
        padding: 24px 18px;
      }
    }
  `]
})
export class Register {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);

  protected readonly isSaving = signal(false);
  protected readonly submitted = signal(false);
  protected readonly showPassword = signal(false);
  protected readonly errorMessage = signal('');

  protected readonly form = this.fb.nonNullable.group(
    {
      fullName: ['', [Validators.required, Validators.maxLength(100)]],
      userName: ['', [Validators.required, Validators.maxLength(50), noAtSymbolValidator]],
      phone: ['', [Validators.required, Validators.maxLength(30)]],
      email: ['', [Validators.required, Validators.email, Validators.maxLength(256)]],
      password: ['', [Validators.required, passwordStrengthValidator]],
      confirmPassword: ['', [Validators.required]]
    },
    { validators: passwordsMatchValidator }
  );

  protected togglePassword() {
    this.showPassword.update(show => !show);
  }

  protected passwordValue(): string {
    return this.form.controls.password.value;
  }

  protected hasMinLength(): boolean {
    return this.passwordValue().length >= 8;
  }

  protected hasUppercase(): boolean {
    return /[A-Z]/.test(this.passwordValue());
  }

  protected hasLowercase(): boolean {
    return /[a-z]/.test(this.passwordValue());
  }

  protected hasDigit(): boolean {
    return /[0-9]/.test(this.passwordValue());
  }

  protected hasSymbol(): boolean {
    return /[^A-Za-z0-9]/.test(this.passwordValue());
  }

  protected showError(controlName: keyof typeof this.form.controls): boolean {
    const control = this.form.controls[controlName];
    return control.invalid && (this.submitted() || control.touched);
  }

  protected showConfirmError(): boolean {
    const confirm = this.form.controls.confirmPassword;
    const mismatch = this.form.hasError('passwordMismatch') && (this.submitted() || confirm.touched);
    return (confirm.invalid && (this.submitted() || confirm.touched)) || mismatch;
  }

  protected register() {
    this.submitted.set(true);
    this.errorMessage.set('');

    if (this.form.invalid) {
      return;
    }

    this.isSaving.set(true);
    const { fullName, userName, phone, email, password } = this.form.getRawValue();

    this.auth
      .register({
        fullName: fullName.trim(),
        userName: userName.trim(),
        phone: phone.trim(),
        email: email.trim(),
        password
      })
      .subscribe({
        next: () => {
          this.router.navigate(['/login'], {
            state: { registeredMessage: 'Account created! Please log in.' }
          });
        },
        error: (response: HttpErrorResponse) => {
          this.errorMessage.set(this.extractErrorMessage(response));
          this.isSaving.set(false);
        }
      });
  }

  private extractErrorMessage(response: HttpErrorResponse): string {
    const detail = response.error?.detail;
    if (typeof detail === 'string' && detail.trim()) {
      return detail;
    }

    const errors = response.error?.errors;
    if (errors && typeof errors === 'object') {
      const firstMessages = Object.values(errors)
        .flat()
        .filter((msg): msg is string => typeof msg === 'string' && msg.trim().length > 0);
      if (firstMessages.length > 0) {
        return firstMessages.join(' ');
      }
    }

    return "We couldn't create your account. Please check your details and try again.";
  }
}
