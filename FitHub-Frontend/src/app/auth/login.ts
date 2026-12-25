import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from './auth.service';

@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class Login implements OnInit {
  private auth = inject(AuthService);
  private router = inject(Router);
  private fb = inject(FormBuilder);

  protected readonly showPassword = signal(false);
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

  ngOnInit() {
    this.auth.loadCurrentUser().subscribe(user => {
      if (user?.roles.includes('Admin')) {
        this.router.navigateByUrl('/admin');
      } else if (user?.roles.includes('Receptionist')) {
        this.router.navigateByUrl('/reception');
      } else if (user?.roles.includes('Trainer')) {
        this.router.navigateByUrl('/trainer/dashboard');
      } else if (user?.roles.includes('Customer')) {
        this.router.navigateByUrl('/customer/home');
      }
    });
  }

  logIn() {
    this.submitted.set(true);
    this.errorMessage.set('');

    if (this.form.invalid) {
      return;
    }

    this.isSaving.set(true);
    const { userName, password } = this.form.getRawValue();

    this.auth.login(userName, password).subscribe({
      next: user => {
        if (user.roles.includes('Admin')) {
          this.router.navigateByUrl('/admin');
        } else if (user.roles.includes('Receptionist')) {
          this.router.navigateByUrl('/reception');
        } else if (user.roles.includes('Trainer')) {
          this.router.navigateByUrl('/trainer/dashboard');
        } else if (user.roles.includes('Customer')) {
          this.router.navigateByUrl('/customer/home');
        } else {
          this.router.navigateByUrl('/packages');
        }
      },
      error: (response: HttpErrorResponse) => {
        this.errorMessage.set(
          response.error?.detail ?? "We couldn't log you in. Please try again."
        );
        this.isSaving.set(false);
      }
    });
  }
}
