import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { EMPTY, Subject, merge } from 'rxjs';
import { catchError, debounceTime, distinctUntilChanged, map, switchMap } from 'rxjs/operators';

import { MembershipPackage } from '../membership-packages/membership-package';
import { MembershipPackageService } from '../membership-packages/membership-package.service';
import {
  CustomerMembershipResponse,
  CustomerMembershipStatus,
  CustomerSearchResult,
  MembershipQuote,
  PaymentMethod,
  ReceptionistService,
  classifyCustomerSearch
} from './receptionist.service';

function todayIsoDate(): string {
  const now = new Date();
  const y = now.getFullYear();
  const m = String(now.getMonth() + 1).padStart(2, '0');
  const d = String(now.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

/**
 * Matches .NET `startDate.AddMonths(months).AddDays(-1)` without local timezone shifts.
 */
function calculateEndDate(startIso: string, durationInMonths: number): string {
  const parts = startIso.split('-').map(Number);
  if (parts.length !== 3 || parts.some(Number.isNaN)) {
    return '';
  }

  const [year, month, day] = parts;
  const totalMonths = month - 1 + durationInMonths;
  const targetYear = year + Math.floor(totalMonths / 12);
  const targetMonthIndex = ((totalMonths % 12) + 12) % 12; // 0-11
  const daysInTargetMonth = new Date(Date.UTC(targetYear, targetMonthIndex + 1, 0)).getUTCDate();
  const clampedDay = Math.min(day, daysInTargetMonth);

  const endUtc = new Date(Date.UTC(targetYear, targetMonthIndex, clampedDay - 1));
  const ey = endUtc.getUTCFullYear();
  const em = String(endUtc.getUTCMonth() + 1).padStart(2, '0');
  const ed = String(endUtc.getUTCDate()).padStart(2, '0');
  return `${ey}-${em}-${ed}`;
}

@Component({
  selector: 'app-sell-membership',
  imports: [ReactiveFormsModule, RouterLink, DecimalPipe],
  templateUrl: './sell-membership.html',
  styleUrl: './sell-membership.css',
  host: {
    '(document:keydown.escape)': 'close()'
  }
})
export class SellMembership implements OnInit {
  private fb = inject(FormBuilder);
  private router = inject(Router);
  private receptionistService = inject(ReceptionistService);
  private packageService = inject(MembershipPackageService);
  private destroyRef = inject(DestroyRef);

  readonly initialCustomer = input<CustomerSearchResult | null>(null);
  readonly closed = output<void>();
  readonly sold = output<void>();

  protected readonly today = todayIsoDate();

  protected readonly searchControl = this.fb.nonNullable.control('');
  protected readonly searchResults = signal<CustomerSearchResult[]>([]);
  protected readonly isSearching = signal(false);
  protected readonly searchNotFound = signal(false);
  protected readonly searchHint = signal('');
  protected readonly searchError = signal('');
  protected readonly selectedCustomer = signal<CustomerSearchResult | null>(null);
  private readonly submitSearch$ = new Subject<string>();
  private lastSearchedQuery = '';

  protected readonly packages = signal<MembershipPackage[]>([]);
  protected readonly isLoadingPackages = signal(true);
  protected readonly packagesError = signal('');

  protected readonly isSubmitting = signal(false);
  protected readonly submitError = signal('');
  protected readonly uncertainError = signal(false);
  protected readonly saleResult = signal<CustomerMembershipResponse | null>(null);

  protected readonly quote = signal<MembershipQuote | null>(null);
  protected readonly isLoadingQuote = signal(false);
  protected readonly quoteError = signal('');
  protected readonly quotedPriceDiffered = signal(false);
  private quoteRequestId = 0;

  protected readonly form = this.fb.group({
    membershipPackageId: this.fb.control<number | null>(null, [Validators.required]),
    startDate: this.fb.nonNullable.control(this.today, [Validators.required]),
    paymentMethod: this.fb.nonNullable.control<PaymentMethod>(0, [Validators.required])
  });

  protected readonly selectedPackageId = signal<number | null>(null);
  protected readonly startDateValue = signal<string>(this.today);

  protected readonly selectedPackage = computed(() => {
    const id = this.selectedPackageId();
    return this.packages().find(p => p.id === id) ?? null;
  });

  protected readonly previewEndDate = computed(() => {
    const pkg = this.selectedPackage();
    const start = this.startDateValue();
    if (!pkg || !start) {
      return '';
    }
    return calculateEndDate(start, pkg.durationInMonths);
  });

  ngOnInit() {
    const initial = this.initialCustomer();
    if (initial) {
      this.selectCustomer(initial);
    }

    this.packageService.getActive().subscribe({
      next: list => {
        this.packages.set(list);
        this.isLoadingPackages.set(false);
      },
      error: () => {
        this.packagesError.set('Could not load membership packages.');
        this.isLoadingPackages.set(false);
      }
    });

    this.form.controls.startDate.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(val => {
        this.startDateValue.set(val);
        this.refreshQuote();
      });

    const typed$ = this.searchControl.valueChanges.pipe(
      map(value => value.trim()),
      debounceTime(300)
    );

    merge(typed$, this.submitSearch$)
      .pipe(
        distinctUntilChanged(),
        switchMap(query => {
          this.lastSearchedQuery = query;
          this.searchResults.set([]);
          this.searchNotFound.set(false);
          this.searchHint.set('');
          this.searchError.set('');

          const parsed = classifyCustomerSearch(query);
          if (parsed.kind === 'empty') {
            this.isSearching.set(false);
            return EMPTY;
          }

          if (parsed.kind === 'short-phone') {
            this.searchHint.set(parsed.hint);
            this.isSearching.set(false);
            return EMPTY;
          }

          this.isSearching.set(true);
          return this.receptionistService.searchCustomers(parsed.value).pipe(
            catchError((err: unknown) => {
              if (err instanceof HttpErrorResponse && err.status === 400) {
                this.searchError.set(
                  err.error?.detail ??
                    'Type at least 4 digits of the phone number or at least 1 letter of the name.'
                );
              } else {
                this.searchError.set('Could not search customers.');
              }
              this.isSearching.set(false);
              return EMPTY;
            })
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(results => {
        this.searchResults.set(results);
        this.searchNotFound.set(results.length === 0);
        this.isSearching.set(false);
      });
  }

  close() {
    this.closed.emit();
  }

  selectPackage(pkg: MembershipPackage) {
    this.form.controls.membershipPackageId.setValue(pkg.id);
    this.selectedPackageId.set(pkg.id);
    this.refreshQuote();
  }

  setPaymentMethod(method: PaymentMethod) {
    this.form.controls.paymentMethod.setValue(method);
  }

  searchCustomer() {
    const query = this.searchControl.value.trim();
    if (query === this.lastSearchedQuery) {
      return;
    }
    this.submitSearch$.next(query);
  }

  selectCustomer(customer: CustomerSearchResult) {
    this.selectedCustomer.set(customer);
    this.searchResults.set([]);
    this.submitError.set('');
    this.uncertainError.set(false);
    this.refreshQuote();
  }

  clearCustomer() {
    this.selectedCustomer.set(null);
    this.saleResult.set(null);
    this.submitError.set('');
    this.uncertainError.set(false);
    this.clearQuote();
  }

  submit() {
    const customer = this.selectedCustomer();
    if (!customer || this.form.invalid || this.isSubmitting()) {
      this.form.markAllAsTouched();
      return;
    }

    const raw = this.form.getRawValue();
    const packageId = Number(raw.membershipPackageId);

    this.isSubmitting.set(true);
    this.submitError.set('');
    this.uncertainError.set(false);

    this.receptionistService
      .assignMembership({
        customerRecordId: customer.id,
        membershipPackageId: packageId,
        startDate: raw.startDate || null,
        paymentMethod: raw.paymentMethod
      })
      .subscribe({
        next: response => {
          const quoted = this.quote();
          const expectedPrice = quoted ? (quoted.finalPrice ?? quoted.regularPrice) : null;
          this.quotedPriceDiffered.set(
            expectedPrice !== null && response.amountPaid !== expectedPrice
          );
          this.saleResult.set(response);
          this.isSubmitting.set(false);
          this.sold.emit();
        },
        error: (err: unknown) => {
          this.isSubmitting.set(false);
          if (this.isNetworkOrTimeoutError(err)) {
            this.uncertainError.set(true);
            return;
          }

          if (err instanceof HttpErrorResponse) {
            const detail = err.error?.detail;
            if (typeof detail === 'string' && detail.trim()) {
              this.submitError.set(detail);
              return;
            }

            const errors = err.error?.errors;
            if (errors && typeof errors === 'object') {
              const messages = Object.values(errors)
                .flat()
                .filter((msg): msg is string => typeof msg === 'string' && msg.trim().length > 0);
              if (messages.length > 0) {
                this.submitError.set(messages.join(' '));
                return;
              }
            }
          }

          this.submitError.set('Could not complete membership sale.');
        }
      });
  }

  startAnother() {
    this.saleResult.set(null);
    this.selectedCustomer.set(null);
    this.selectedPackageId.set(null);
    this.submitError.set('');
    this.uncertainError.set(false);
    this.quotedPriceDiffered.set(false);
    this.clearQuote();
    this.form.reset({
      membershipPackageId: null,
      startDate: this.today,
      paymentMethod: 0
    });
  }

  private clearQuote() {
    this.quoteRequestId++;
    this.quote.set(null);
    this.isLoadingQuote.set(false);
    this.quoteError.set('');
  }

  private refreshQuote() {
    const customer = this.selectedCustomer();
    const packageId = this.selectedPackageId();
    const startDate = this.startDateValue();

    if (!customer || packageId === null || !startDate) {
      this.clearQuote();
      return;
    }

    const requestId = ++this.quoteRequestId;
    this.isLoadingQuote.set(true);
    this.quoteError.set('');

    this.receptionistService.getQuote(customer.id, packageId, startDate).subscribe({
      next: result => {
        if (requestId !== this.quoteRequestId) {
          return;
        }
        this.quote.set(result);
        this.isLoadingQuote.set(false);
      },
      error: (err: unknown) => {
        if (requestId !== this.quoteRequestId) {
          return;
        }
        this.quote.set(null);
        this.isLoadingQuote.set(false);
        if (err instanceof HttpErrorResponse && (err.status === 400 || err.status === 404)) {
          const detail = err.error?.detail;
          if (typeof detail === 'string' && detail.trim()) {
            this.quoteError.set(detail);
            return;
          }
        }
        this.quoteError.set('The final price will be confirmed by the server.');
      }
    });
  }

  formatPaymentMethod(method: PaymentMethod): string {
    return method === 1 ? 'Bank transfer' : 'Cash';
  }

  protected switchToDailyPass() {
    const customer = this.selectedCustomer();
    this.closed.emit();
    if (customer) {
      this.router.navigate(['/reception/daily-pass'], {
        state: {
          customer: {
            id: customer.id,
            fullName: customer.fullName,
            phone: customer.phone
          }
        }
      });
    } else {
      this.router.navigate(['/reception/daily-pass']);
    }
  }

  formatMembershipStatus(status: CustomerMembershipStatus | string): string {
    switch (status) {
      case 0:
      case 'Active':
        return 'Active';
      case 1:
      case 'Expired':
        return 'Expired';
      case 2:
      case 'Cancelled':
        return 'Cancelled';
      case 3:
      case 'Scheduled':
        return 'Scheduled';
      default:
        return String(status);
    }
  }

  private isNetworkOrTimeoutError(err: unknown): boolean {
    if (err instanceof HttpErrorResponse) {
      return err.status === 0;
    }
    return err instanceof Error && err.name === 'TimeoutError';
  }
}
