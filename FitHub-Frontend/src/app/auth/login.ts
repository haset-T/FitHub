import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from './auth.service';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './login.html'
})
export class Login {
  private auth = inject(AuthService);
  private router = inject(Router);
  private fb = inject(FormBuilder);

  protected readonly isSaving = signal(false);
  protected readonly submitted = signal(false);
  protected readonly errorMessage = signal('');
  protected readonly successMessage = signal(
    (this.router.getCurrentNavigation()?.extras.state as { registeredMessage?: string } | undefined)
      ?.registeredMessage ??
      (history.state as { registeredMessage?: string } | undefined)?.registeredMessage ??
      ''
  );

  protected readonly form = this.fb.nonNullable.group({
    userName: ['', Validators.required],
    password: ['', Validators.required]
  });

  logIn() {
    this.submitted.set(true);
    this.errorMessage.set('');

    if (this.form.invalid) {
      return;
    }

    this.isSaving.set(true);
    const { userName, password } = this.form.getRawValue();

    this.auth.login(userName, password).subscribe({
      next: user =>
        this.router.navigateByUrl(user.roles.includes('Receptionist') ? '/reception' : '/packages'),
      error: (response: HttpErrorResponse) => {
        this.errorMessage.set(
          response.error?.detail ?? "We couldn't log you in. Please try again."
        );
        this.isSaving.set(false);
      }
    });
  }
}
