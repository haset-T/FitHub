import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnDestroy, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { Subscription } from 'rxjs';

import { CustomerSearchResult, ReceptionistService } from './receptionist.service';

const FULL_PHONE_PATTERN = /^(\+?251|0)?[79]\d{8}$/;

@Component({
  selector: 'app-register-walk-in',
  imports: [ReactiveFormsModule],
  templateUrl: './register-walk-in.html',
  styleUrl: './register-walk-in.css'
})
export class RegisterWalkIn implements OnDestroy {
  private service = inject(ReceptionistService);
  private fb = inject(FormBuilder);
  private route = inject(ActivatedRoute);
  private router = inject(Router);

  private searchSub?: Subscription;
  private searchInputSub: Subscription;
  private queryParamSub: Subscription;
  private searchToken = 0;

  protected readonly activeTab = signal<'find' | 'register'>('find');

  protected readonly searchControl = this.fb.nonNullable.control('');
  protected readonly searchForm = this.fb.group({
    phone: this.searchControl
  });
  protected readonly searchResults = signal<CustomerSearchResult[]>([]);
  protected readonly isSearching = signal(false);
  protected readonly searchNotFound = signal(false);
  protected readonly searchError = signal('');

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

  constructor() {
    this.queryParamSub = this.route.queryParamMap.subscribe(params => {
      this.activeTab.set(params.get('tab') === 'register' ? 'register' : 'find');
    });

    this.searchInputSub = this.searchControl.valueChanges.subscribe(() => {
      this.searchToken++;
      this.searchSub?.unsubscribe();
      this.isSearching.set(false);
      this.searchResults.set([]);
      this.searchNotFound.set(false);
      this.searchError.set('');
    });
  }

  ngOnDestroy() {
    this.searchSub?.unsubscribe();
    this.searchInputSub.unsubscribe();
    this.queryParamSub.unsubscribe();
  }

  protected selectTab(tab: 'find' | 'register') {
    this.activeTab.set(tab);
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: tab === 'register' ? { tab: 'register' } : {}
    });
  }

  protected registerFromSearch() {
    const raw = this.searchControl.getRawValue().trim();
    const cleaned = raw.replace(/[\s\-()]/g, '');
    if (FULL_PHONE_PATTERN.test(cleaned)) {
      this.form.controls.phone.setValue(raw);
    }
    this.selectTab('register');
  }

  protected searchCustomer() {
    const query = this.searchControl.getRawValue().trim();

    this.searchResults.set([]);
    this.searchNotFound.set(false);
    this.searchError.set('');

    if (!query) {
      return;
    }

    const token = ++this.searchToken;
    this.searchSub?.unsubscribe();
    this.isSearching.set(true);

    this.searchSub = this.service.searchCustomers(query).subscribe({
      next: results => {
        if (token !== this.searchToken) {
          return;
        }
        this.searchResults.set(results);
        this.searchNotFound.set(results.length === 0);
        this.isSearching.set(false);
      },
      error: (response: HttpErrorResponse) => {
        if (token !== this.searchToken) {
          return;
        }
        if (response.status === 400) {
          this.searchError.set(
            response.error?.detail ??
              'Type at least 4 digits of the phone number or at least 1 letter of the name.'
          );
        } else {
          this.searchError.set("We couldn't search customers. Please try again.");
        }
        this.isSearching.set(false);
      }
    });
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
          this.searchResults.set([]);
          this.searchNotFound.set(false);
          this.searchError.set('');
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
