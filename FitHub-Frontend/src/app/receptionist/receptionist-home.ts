import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { RecentMembership } from './recent-membership';
import { ReceptionistService } from './receptionist.service';

const STATUS_LABELS: Record<number, string> = {
  0: 'Active',
  1: 'Expired',
  2: 'Cancelled',
  3: 'Scheduled'
};

@Component({
  selector: 'app-receptionist-home',
  imports: [ReactiveFormsModule],
  templateUrl: './receptionist-home.html'
})
export class ReceptionistHome implements OnInit {
  private service = inject(ReceptionistService);
  private fb = inject(FormBuilder);

  protected readonly pageSize = 10;
  protected readonly page = signal(1);
  protected readonly memberships = signal<RecentMembership[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');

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

  ngOnInit() {
    this.loadPage(1);
  }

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

  protected statusLabel(status: number): string {
    return STATUS_LABELS[status] ?? 'Unknown';
  }

  protected previousPage() {
    if (this.page() > 1) {
      this.loadPage(this.page() - 1);
    }
  }

  protected nextPage() {
    if (this.memberships().length >= this.pageSize) {
      this.loadPage(this.page() + 1);
    }
  }

  protected refresh() {
    this.loadPage(this.page());
  }

  private loadPage(page: number) {
    this.isLoading.set(true);
    this.errorMessage.set('');

    this.service.getRecent(page, this.pageSize).subscribe({
      next: items => {
        this.page.set(page);
        this.memberships.set(items);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set("We couldn't load recent memberships. Please try again.");
        this.isLoading.set(false);
      }
    });
  }
}
