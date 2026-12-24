import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, HostListener, OnDestroy, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, FormsModule, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { EMPTY, Subject, Subscription, merge, of } from 'rxjs';
import { catchError, debounceTime, distinctUntilChanged, map, switchMap, tap } from 'rxjs/operators';

import {
  CustomerSearchResult,
  ReceptionistService,
  classifyCustomerSearch
} from './receptionist.service';
import {
  ReceptionTrainer,
  ReceptionistTrainersService
} from './receptionist-trainers.service';
import { SellMembership } from './sell-membership';
import {
  addDaysIso,
  computeTrainerPeriodEndDate,
  formatAssignmentPeriod,
  formatTrainerClientCount,
  isMembershipEndsBeforePeriodError,
  localTodayIso,
  trainerTotalClients
} from './trainer-period.util';

const FULL_PHONE_PATTERN = /^(\+?251|0)?[79]\d{8}$/;
const DAY_ORDER = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];
const DAY_SHORT: Record<string, string> = {
  Monday: 'Mon',
  Tuesday: 'Tue',
  Wednesday: 'Wed',
  Thursday: 'Thu',
  Friday: 'Fri',
  Saturday: 'Sat',
  Sunday: 'Sun'
};

@Component({
  selector: 'app-register-walk-in',
  imports: [ReactiveFormsModule, FormsModule, SellMembership],
  templateUrl: './register-walk-in.html',
  styleUrl: './register-walk-in.css'
})
export class RegisterWalkIn implements OnDestroy {
  private service = inject(ReceptionistService);
  private trainersService = inject(ReceptionistTrainersService);
  private fb = inject(FormBuilder);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private destroyRef = inject(DestroyRef);

  private queryParamSub: Subscription;
  private readonly submitSearch$ = new Subject<string>();
  private readonly trainerFilter$ = new Subject<{
    search: string;
    specialty: string;
    gender: string;
    fewestFirst: boolean;
  }>();
  private lastSearchedQuery = '';
  private lastTrainerTriggerEl: HTMLElement | null = null;

  protected readonly activeTab = signal<'find' | 'register'>('find');
  protected readonly sellTarget = signal<CustomerSearchResult | null>(null);

  protected readonly searchControl = this.fb.nonNullable.control('');
  protected readonly searchForm = this.fb.group({
    phone: this.searchControl
  });
  protected readonly searchResults = signal<CustomerSearchResult[]>([]);
  protected readonly isSearching = signal(false);
  protected readonly searchNotFound = signal(false);
  protected readonly searchHint = signal('');
  protected readonly searchError = signal('');
  protected readonly trainerSuccessMessage = signal('');

  // Assign / Change trainer modal state
  protected readonly genderOptions = ['Male', 'Female'];
  protected readonly trainerTargetCustomer = signal<CustomerSearchResult | null>(null);
  protected readonly trainerPickerSearch = signal('');
  protected readonly trainerPickerSpecialty = signal('');
  protected readonly trainerPickerGender = signal('');
  protected readonly trainerPickerFewestFirst = signal(false);
  protected readonly trainerSpecialties = signal<string[]>([]);
  protected readonly trainerSpecialtiesError = signal(false);
  protected readonly availableTrainers = signal<ReceptionTrainer[]>([]);
  protected readonly isLoadingTrainers = signal(false);
  protected readonly trainerPickerError = signal('');
  protected readonly selectedTrainer = signal<ReceptionTrainer | null>(null);
  protected readonly trainerNote = signal('');
  protected readonly trainerStartDate = signal(localTodayIso());
  protected readonly trainerMinDate = localTodayIso();
  protected readonly trainerMaxDate = computed(() => {
    const t = this.selectedTrainer();
    return addDaysIso(this.trainerMinDate, t?.maxStartDaysAhead ?? 0);
  });
  protected readonly trainerPeriodEndDate = computed(() =>
    computeTrainerPeriodEndDate(this.trainerStartDate())
  );
  protected readonly trainerConfirmMessage = signal('');
  protected readonly trainerBusyConfirmMessage = signal('');
  protected readonly isSavingTrainer = signal(false);
  protected readonly trainerActionError = signal('');

  // End trainer confirmation modal state
  protected readonly endTrainerCustomer = signal<CustomerSearchResult | null>(null);
  protected readonly isEndingTrainer = signal(false);
  protected readonly endTrainerError = signal('');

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
          return this.service.searchCustomers(parsed.value).pipe(
            catchError((response: HttpErrorResponse) => {
              if (response.status === 400) {
                this.searchError.set(
                  response.error?.detail ??
                    'Type at least 4 digits of the phone number or at least 1 letter of the name.'
                );
              } else {
                this.searchError.set("We couldn't search customers. Please try again.");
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

    this.trainerFilter$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(
          (a, b) =>
            a.search === b.search &&
            a.specialty === b.specialty &&
            a.gender === b.gender &&
            a.fewestFirst === b.fewestFirst
        ),
        tap(() => {
          this.isLoadingTrainers.set(true);
          this.trainerPickerError.set('');
        }),
        switchMap(({ search, specialty, gender, fewestFirst }) =>
          this.trainersService
            .getTrainers({
              search: search.trim(),
              specialty: specialty.trim(),
              gender,
              sort: fewestFirst ? 'fewestClients' : '',
              includeInactive: false
            })
            .pipe(
              catchError(() => {
                this.trainerPickerError.set("We couldn't load trainers. Please try again.");
                this.isLoadingTrainers.set(false);
                return of(null);
              })
            )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(items => {
        if (items !== null) {
          this.availableTrainers.set(items);
          this.isLoadingTrainers.set(false);
        }
      });
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.trainerTargetCustomer() && !this.isSavingTrainer()) {
      this.closeTrainerModal();
    } else if (this.endTrainerCustomer() && !this.isEndingTrainer()) {
      this.closeEndTrainerModal();
    }
  }

  ngOnDestroy() {
    this.queryParamSub.unsubscribe();
  }

  protected selectTab(tab: 'find' | 'register') {
    this.activeTab.set(tab);
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: tab === 'register' ? { tab: 'register' } : {}
    });
  }

  protected openSellModal(customer: CustomerSearchResult) {
    this.sellTarget.set(customer);
  }

  protected closeSellModal() {
    this.sellTarget.set(null);
  }

  protected openTrainerModal(customer: CustomerSearchResult, event: Event) {
    this.lastTrainerTriggerEl = event.currentTarget as HTMLElement | null;
    this.trainerTargetCustomer.set(customer);
    this.trainerPickerSearch.set('');
    this.trainerPickerSpecialty.set('');
    this.trainerPickerGender.set('');
    this.trainerPickerFewestFirst.set(false);
    this.selectedTrainer.set(null);
    this.trainerNote.set('');
    this.trainerActionError.set('');
    this.trainerPickerError.set('');
    this.trainerSuccessMessage.set('');
    this.loadTrainerSpecialties();
    this.loadActiveTrainers();
  }

  protected closeTrainerModal() {
    this.trainerTargetCustomer.set(null);
    this.trainerActionError.set('');
    this.isSavingTrainer.set(false);
    const el = this.lastTrainerTriggerEl;
    this.lastTrainerTriggerEl = null;
    if (el) {
      setTimeout(() => el.focus(), 0);
    }
  }

  protected onTrainerSearchChange(value: string) {
    this.trainerPickerSearch.set(value);
    this.emitTrainerFilters();
  }

  protected onTrainerSpecialtyChange(value: string) {
    this.trainerPickerSpecialty.set(value);
    this.emitTrainerFilters();
  }

  protected onTrainerGenderChange(value: string) {
    this.trainerPickerGender.set(value);
    this.emitTrainerFilters();
  }

  protected toggleTrainerFewestFirst() {
    this.trainerPickerFewestFirst.update(v => !v);
    this.emitTrainerFilters();
  }

  protected retryTrainerSpecialties() {
    this.loadTrainerSpecialties();
  }

  protected hasTrainerPickerFilters(): boolean {
    return (
      this.trainerPickerSearch().trim().length > 0 ||
      this.trainerPickerSpecialty() !== '' ||
      this.trainerPickerGender() !== '' ||
      this.trainerPickerFewestFirst()
    );
  }

  private emitTrainerFilters() {
    this.trainerFilter$.next({
      search: this.trainerPickerSearch(),
      specialty: this.trainerPickerSpecialty(),
      gender: this.trainerPickerGender(),
      fewestFirst: this.trainerPickerFewestFirst()
    });
  }

  protected selectTrainer(trainer: ReceptionTrainer) {
    this.selectedTrainer.set(trainer);
    this.trainerActionError.set('');
  }

  protected clearSelectedTrainer() {
    this.selectedTrainer.set(null);
    this.trainerActionError.set('');
  }

  protected clientCountLabel(count: number): string {
    return count === 1 ? '1 client' : `${count} clients`;
  }

  protected formatTrainerHours(trainer: ReceptionTrainer): string {
    if (!trainer.shifts || trainer.shifts.length === 0) {
      return '';
    }
    const sorted = [...trainer.shifts].sort(
      (a, b) => DAY_ORDER.indexOf(a.dayOfWeek) - DAY_ORDER.indexOf(b.dayOfWeek)
    );
    return sorted
      .map(s => `${DAY_SHORT[s.dayOfWeek] ?? s.dayOfWeek} ${s.startTime.slice(0, 5)}–${s.endTime.slice(0, 5)}`)
      .join(', ');
  }

  protected clientCountText(trainer: ReceptionTrainer): string {
    return formatTrainerClientCount(trainer);
  }

  protected isTrainerFull(trainer: ReceptionTrainer): boolean {
    return trainerTotalClients(trainer) >= trainer.maxClients;
  }

  protected cancelTrainerConfirm() {
    this.trainerConfirmMessage.set('');
    this.trainerBusyConfirmMessage.set('');
  }

  protected confirmTrainerAssignment(confirmMembershipEndsBeforePeriod = false, confirmBusy = false) {
    const customer = this.trainerTargetCustomer();
    const trainer = this.selectedTrainer();
    if (!customer || !trainer || this.isSavingTrainer() || this.isTrainerFull(trainer)) {
      return;
    }

    const totalClients = trainerTotalClients(trainer);
    if (!confirmBusy && !confirmMembershipEndsBeforePeriod && totalClients >= trainer.busyThreshold) {
      this.trainerBusyConfirmMessage.set(
        `This trainer already has ${totalClients} clients and may be busy. Continue or choose another?`
      );
      return;
    }
    this.trainerBusyConfirmMessage.set('');

    const note = this.trainerNote().trim() || null;
    if (note && note.length > 300) {
      this.trainerActionError.set('Note must be at most 300 characters.');
      return;
    }

    this.isSavingTrainer.set(true);
    this.trainerActionError.set('');

    const isChange = !!customer.currentTrainerId;
    const req$ = isChange
      ? this.trainersService.changeTrainer(customer.id, { trainerProfileId: trainer.id, note })
      : this.trainersService.assignTrainer({
          customerRecordId: customer.id,
          trainerProfileId: trainer.id,
          note,
          startDate: this.trainerStartDate() || null,
          confirmMembershipEndsBeforePeriod
        });

    req$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: assignment => {
        this.isSavingTrainer.set(false);
        this.trainerConfirmMessage.set('');
        this.searchResults.update(list =>
          list.map(c =>
            c.id === customer.id
              ? {
                  ...c,
                  currentTrainerId: assignment.trainerProfileId,
                  currentTrainerName: assignment.trainerFullName,
                  currentTrainerIsActive: assignment.trainerIsActive
                }
              : c
          )
        );
        const periodText = formatAssignmentPeriod(assignment.startDate, assignment.periodEndDate);
        this.trainerSuccessMessage.set(
          isChange
            ? `Changed ${customer.fullName}'s trainer to ${trainer.fullName}${periodText}.`
            : `Assigned ${trainer.fullName} to ${customer.fullName}${periodText}.`
        );
        this.closeTrainerModal();
      },
      error: (response: HttpErrorResponse) => {
        this.isSavingTrainer.set(false);
        const detail = response.error?.detail ?? '';
        if (!confirmMembershipEndsBeforePeriod && isMembershipEndsBeforePeriodError(response.status, detail)) {
          this.trainerConfirmMessage.set(detail);
          return;
        }
        this.trainerConfirmMessage.set('');
        this.trainerActionError.set(
          detail || "We couldn't save the trainer assignment. Please try again."
        );
      }
    });
  }

  protected openEndTrainerModal(customer: CustomerSearchResult, event: Event) {
    this.lastTrainerTriggerEl = event.currentTarget as HTMLElement | null;
    this.endTrainerCustomer.set(customer);
    this.endTrainerError.set('');
    this.trainerSuccessMessage.set('');
  }

  protected closeEndTrainerModal() {
    this.endTrainerCustomer.set(null);
    this.endTrainerError.set('');
    this.isEndingTrainer.set(false);
    const el = this.lastTrainerTriggerEl;
    this.lastTrainerTriggerEl = null;
    if (el) {
      setTimeout(() => el.focus(), 0);
    }
  }

  protected confirmEndTrainer() {
    const customer = this.endTrainerCustomer();
    if (!customer || this.isEndingTrainer()) {
      return;
    }

    this.isEndingTrainer.set(true);
    this.endTrainerError.set('');

    this.trainersService
      .endTrainer(customer.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.isEndingTrainer.set(false);
          this.searchResults.update(list =>
            list.map(c =>
              c.id === customer.id
                ? {
                    ...c,
                    currentTrainerId: null,
                    currentTrainerName: null,
                    currentTrainerIsActive: null
                  }
                : c
            )
          );
          this.trainerSuccessMessage.set(`Ended trainer assignment for ${customer.fullName}.`);
          this.closeEndTrainerModal();
        },
        error: (response: HttpErrorResponse) => {
          this.isEndingTrainer.set(false);
          this.endTrainerError.set(
            response.error?.detail ?? "We couldn't end the trainer assignment. Please try again."
          );
        }
      });
  }

  private loadTrainerSpecialties() {
    this.trainerSpecialtiesError.set(false);
    this.trainersService
      .getSpecialties()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: items => {
          const seen = new Set<string>();
          const unique = items
            .map(s => s.trim().replace(/\s+/g, ' '))
            .filter(s => {
              if (!s) {
                return false;
              }
              const key = s.toLowerCase();
              if (seen.has(key)) {
                return false;
              }
              seen.add(key);
              return true;
            })
            .sort((a, b) => a.localeCompare(b, undefined, { sensitivity: 'base' }));
          this.trainerSpecialties.set(unique);
        },
        error: () => {
          this.trainerSpecialtiesError.set(true);
        }
      });
  }

  private loadActiveTrainers() {
    this.isLoadingTrainers.set(true);
    this.trainerPickerError.set('');
    this.trainersService
      .getTrainers({
        search: this.trainerPickerSearch().trim(),
        specialty: this.trainerPickerSpecialty().trim(),
        gender: this.trainerPickerGender(),
        sort: this.trainerPickerFewestFirst() ? 'fewestClients' : '',
        includeInactive: false
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: items => {
          this.availableTrainers.set(items);
          this.isLoadingTrainers.set(false);
        },
        error: () => {
          this.trainerPickerError.set("We couldn't load trainers. Please try again.");
          this.isLoadingTrainers.set(false);
        }
      });
  }

  protected clearSearch() {
    this.searchControl.setValue('');
  }

  protected getInitials(fullName: string): string {
    const parts = fullName.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) {
      return '?';
    }
    if (parts.length === 1) {
      return parts[0].slice(0, 2).toUpperCase();
    }
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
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
    if (query === this.lastSearchedQuery) {
      return;
    }
    this.submitSearch$.next(query);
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
