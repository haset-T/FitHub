import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { ReceptionistService } from './receptionist.service';

@Component({
  selector: 'app-register-walk-in',
  imports: [ReactiveFormsModule],
  templateUrl: './register-walk-in.html',
  styleUrl: './register-walk-in.css'
})
export class RegisterWalkIn {
  private service = inject(ReceptionistService);
  private fb = inject(FormBuilder);

  protected readonly isSaving = signal(false);
  protected readonly submitted = signal(false);
  protected readonly formError = signal('');
  protected readonly formSuccess = signal('');
  protected readonly fieldErrors = signal<Partial<Record<string, string[]>>>({});

  protected readonly form = this.fb.group({
    fullName: this.fb.nonNullable.control('', [
      Validators.required,
      Validators.maxLength(100)
    ]),
    phone: this.fb.nonNullable.control('', [
      Validators.required,
      Validators.maxLength(30)
    ]),
    email: this.fb.nonNullable.control('', [
      Validators.email,
      Validators.maxLength(256)
    ])
  });

  protected registerWalkIn() {
    if (this.isSaving()) {
      return;
    }

    this.submitted.set(true);
    this.formError.set('');
    this.formSuccess.set('');
    this.fieldErrors.set({});

    if (this.form.invalid) {
      return;
    }

    const { fullName, phone, email } = this.form.getRawValue();
    const trimmedEmail = email.trim();

    this.isSaving.set(true);

    this.service
      .registerWalkIn({
        fullName,
        phone,
        email: trimmedEmail ? trimmedEmail : null
      })
      .subscribe({
        next: record => {
          this.formSuccess.set(`Registered ${record.fullName} (${record.phone}).`);
          this.form.reset();
          this.submitted.set(false);
          this.isSaving.set(false);
        },
        error: (response: HttpErrorResponse) => {
          if (response.status === 400 || response.status === 409) {
            const problem = response.error;
            if (problem?.errors) {
              this.fieldErrors.set(problem.errors);
              this.formError.set('Please check your details.');
            } else {
              this.formError.set(
                problem?.detail ?? "We couldn't register the customer. Please try again."
              );
            }
          } else {
            this.formError.set("We couldn't register the customer. Please try again.");
          }

          this.isSaving.set(false);
        }
      });
  }
}
