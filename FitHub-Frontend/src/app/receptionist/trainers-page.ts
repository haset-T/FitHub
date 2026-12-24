import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  DestroyRef,
  ElementRef,
  HostListener,
  OnInit,
  computed,
  inject,
  signal,
  viewChild
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import {
  addDaysIso,
  computeTrainerPeriodEndDate,
  formatAssignmentPeriod,
  formatTrainerClientCount,
  isMembershipEndsBeforePeriodError,
  localTodayIso,
  trainerTotalClients
} from './trainer-period.util';
import {
  EMPTY,
  Subject,
  catchError,
  debounce,
  debounceTime,
  distinctUntilChanged,
  of,
  switchMap,
  tap,
  timer
} from 'rxjs';

import {
  CustomerSearchResult,
  ReceptionistService,
  classifyCustomerSearch
} from './receptionist.service';
import {
  ReceptionTrainer,
  ReceptionTrainerQuery,
  ReceptionistTrainersService
} from './receptionist-trainers.service';

export type TrainerStatusFilter = 'all' | 'active' | 'inactive';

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
  selector: 'app-trainers-page',
  imports: [FormsModule],
  templateUrl: './trainers-page.html',
  styleUrl: './trainers-page.css'
})
export class TrainersPage implements OnInit {
  private service = inject(ReceptionistTrainersService);
  private customerService = inject(ReceptionistService);
  private destroyRef = inject(DestroyRef);

  protected readonly daysOfWeek = DAY_ORDER;
  protected readonly genderOptions = ['Male', 'Female'];

  protected readonly trainers = signal<ReceptionTrainer[]>([]);
  protected readonly specialties = signal<string[]>([]);
  protected readonly specialtiesError = signal(false);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');
  protected readonly successMessage = signal('');
  protected readonly searchQuery = signal('');
  protected readonly specialtyFilter = signal('');
  protected readonly dayFilter = signal('');
  protected readonly genderFilter = signal('');
  protected readonly statusFilter = signal<TrainerStatusFilter>('all');
  protected readonly fewestFirst = signal(false);
  protected readonly failedPhotos = signal<Record<number, boolean>>({});

  // Assign modal state
  protected readonly assignTarget = signal<ReceptionTrainer | null>(null);
  protected readonly customerSearchQuery = signal('');
  protected readonly customerResults = signal<CustomerSearchResult[]>([]);
  protected readonly isSearchingCustomers = signal(false);
  protected readonly customerSearchHint = signal('');
  protected readonly customerSearchError = signal('');
  protected readonly customerNotFound = signal(false);
  protected readonly selectedCustomer = signal<CustomerSearchResult | null>(null);
  protected readonly assignNote = signal('');
  protected readonly assignStartDate = signal(localTodayIso());
  protected readonly assignMinDate = localTodayIso();
  protected readonly assignMaxDate = computed(() => {
    const t = this.assignTarget();
    return addDaysIso(this.assignMinDate, t?.maxStartDaysAhead ?? 0);
  });
  protected readonly assignPeriodEndDate = computed(() =>
    computeTrainerPeriodEndDate(this.assignStartDate())
  );
  protected readonly assignConfirmMessage = signal('');
  protected readonly busyConfirmMessage = signal('');
  protected readonly isSubmitting = signal(false);
  protected readonly assignError = signal('');

  protected readonly searchInput = viewChild<ElementRef<HTMLInputElement>>('searchInput');

  private lastTriggerEl: HTMLElement | null = null;
  private readonly filter$ = new Subject<{ query: ReceptionTrainerQuery; immediate?: boolean }>();
  private readonly customerSearch$ = new Subject<string>();

  protected readonly hasActiveFilters = computed(
    () =>
      this.searchQuery().trim().length > 0 ||
      this.specialtyFilter() !== '' ||
      this.dayFilter() !== '' ||
      this.genderFilter() !== '' ||
      this.statusFilter() !== 'all' ||
      this.fewestFirst()
  );

  protected readonly filteredTrainers = computed(() => {
    const filter = this.statusFilter();
    const list = this.trainers();
    if (filter === 'active') {
      return list.filter(t => t.isActive);
    }
    if (filter === 'inactive') {
      return list.filter(t => !t.isActive);
    }
    return list;
  });

  protected readonly hasCurrentTrainer = computed(() => {
    const customer = this.selectedCustomer();
    return !!customer?.currentTrainerId;
  });

  protected readonly isSameTrainer = computed(() => {
    const customer = this.selectedCustomer();
    const trainer = this.assignTarget();
    return !!customer && !!trainer && customer.currentTrainerId === trainer.id;
  });

  protected readonly skeletonItems = [1, 2, 3, 4, 5, 6];

  ngOnInit() {
    this.filter$
      .pipe(
        debounce(event => (event.immediate ? of(0) : timer(300))),
        distinctUntilChanged(
          (a, b) =>
            !b.immediate &&
            a.query.search === b.query.search &&
            a.query.specialty === b.query.specialty &&
            a.query.dayOfWeek === b.query.dayOfWeek &&
            a.query.gender === b.query.gender &&
            a.query.sort === b.query.sort &&
            a.query.includeInactive === b.query.includeInactive
        ),
        tap(() => {
          this.isLoading.set(true);
          this.errorMessage.set('');
        }),
        switchMap(({ query }) =>
          this.service.getTrainers(query).pipe(
            catchError(() => {
              this.errorMessage.set("We couldn't load trainers. Please try again.");
              this.isLoading.set(false);
              return of(null);
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(items => {
        if (items !== null) {
          this.trainers.set(items);
          this.isLoading.set(false);
        }
      });

    this.customerSearch$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(),
        switchMap(raw => {
          this.customerResults.set([]);
          this.customerNotFound.set(false);
          this.customerSearchHint.set('');
          this.customerSearchError.set('');

          const parsed = classifyCustomerSearch(raw);
          if (parsed.kind === 'empty') {
            this.isSearchingCustomers.set(false);
            return EMPTY;
          }
          if (parsed.kind === 'short-phone') {
            this.customerSearchHint.set(parsed.hint);
            this.isSearchingCustomers.set(false);
            return EMPTY;
          }

          this.isSearchingCustomers.set(true);
          return this.customerService.searchCustomers(parsed.value).pipe(
            catchError((response: HttpErrorResponse) => {
              this.customerSearchError.set(
                response.error?.detail ?? "We couldn't search customers. Please try again."
              );
              this.isSearchingCustomers.set(false);
              return EMPTY;
            })
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(results => {
        this.customerResults.set(results);
        this.customerNotFound.set(results.length === 0);
        this.isSearchingCustomers.set(false);
      });

    this.loadSpecialties();
    this.loadImmediate();
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.assignTarget() && !this.isSubmitting()) {
      this.closeAssignModal();
    }
  }

  protected onSearchChange(value: string) {
    this.searchQuery.set(value);
    this.emitFilters();
  }

  protected onSpecialtyChange(value: string) {
    this.specialtyFilter.set(value);
    this.emitFilters();
  }

  protected onDayChange(value: string) {
    this.dayFilter.set(value);
    this.emitFilters();
  }

  protected onGenderChange(value: string) {
    this.genderFilter.set(value);
    this.emitFilters();
  }

  protected setFilter(filter: TrainerStatusFilter) {
    this.statusFilter.set(filter);
    this.emitFilters();
  }

  protected toggleFewestFirst() {
    this.fewestFirst.update(v => !v);
    this.emitFilters();
  }

  protected resetFilters() {
    this.searchQuery.set('');
    this.specialtyFilter.set('');
    this.dayFilter.set('');
    this.genderFilter.set('');
    this.statusFilter.set('all');
    this.fewestFirst.set(false);
    this.filter$.next({ query: this.currentQuery(), immediate: true });
    setTimeout(() => this.searchInput()?.nativeElement.focus(), 0);
  }

  protected refresh() {
    this.loadSpecialties();
    this.loadImmediate();
  }

  protected retrySpecialties() {
    this.loadSpecialties();
  }

  protected clientCountLabel(count: number): string {
    return count === 1 ? '1 client' : `${count} clients`;
  }

  protected onPhotoError(trainerId: number) {
    this.failedPhotos.update(prev => ({ ...prev, [trainerId]: true }));
  }

  protected showPhoto(trainer: ReceptionTrainer): boolean {
    return !!trainer.photoUrl && !this.failedPhotos()[trainer.id];
  }

  protected initials(fullName: string): string {
    const parts = fullName.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'T';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  protected formatHours(trainer: ReceptionTrainer): string {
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

  protected openAssignModal(trainer: ReceptionTrainer, event: Event) {
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.assignTarget.set(trainer);
    this.customerSearchQuery.set('');
    this.customerResults.set([]);
    this.customerSearchHint.set('');
    this.customerSearchError.set('');
    this.customerNotFound.set(false);
    this.selectedCustomer.set(null);
    this.assignNote.set('');
    this.assignError.set('');
    this.isSubmitting.set(false);
    this.successMessage.set('');
  }

  protected closeAssignModal() {
    this.assignTarget.set(null);
    this.assignError.set('');
    this.isSubmitting.set(false);
    const el = this.lastTriggerEl;
    this.lastTriggerEl = null;
    if (el) {
      setTimeout(() => el.focus(), 0);
    }
  }

  protected onCustomerSearchChange(value: string) {
    this.customerSearchQuery.set(value);
    this.customerSearch$.next(value.trim());
  }

  protected selectCustomer(customer: CustomerSearchResult) {
    this.selectedCustomer.set(customer);
    this.assignError.set('');
  }

  protected clearSelectedCustomer() {
    this.selectedCustomer.set(null);
    this.assignError.set('');
  }

  protected clientCountText(trainer: ReceptionTrainer): string {
    return formatTrainerClientCount(trainer);
  }

  protected isTrainerFull(trainer: ReceptionTrainer): boolean {
    return trainerTotalClients(trainer) >= trainer.maxClients;
  }

  protected isTrainerBusy(trainer: ReceptionTrainer): boolean {
    const total = trainerTotalClients(trainer);
    return total >= trainer.busyThreshold && total < trainer.maxClients;
  }

  protected cancelAssignConfirm() {
    this.assignConfirmMessage.set('');
    this.busyConfirmMessage.set('');
  }

  protected confirmAssign(confirmMembershipEndsBeforePeriod = false, confirmBusy = false) {
    const trainer = this.assignTarget();
    const customer = this.selectedCustomer();
    if (!trainer || !customer || this.isSubmitting() || this.isSameTrainer() || this.isTrainerFull(trainer)) {
      return;
    }

    const totalClients = trainerTotalClients(trainer);
    if (!confirmBusy && !confirmMembershipEndsBeforePeriod && totalClients >= trainer.busyThreshold) {
      this.busyConfirmMessage.set(
        `This trainer already has ${totalClients} clients and may be busy. Continue or choose another?`
      );
      return;
    }
    this.busyConfirmMessage.set('');

    const note = this.assignNote().trim() || null;
    if (note && note.length > 300) {
      this.assignError.set('Note must be at most 300 characters.');
      return;
    }

    this.isSubmitting.set(true);
    this.assignError.set('');

    const isChange = !!customer.currentTrainerId;
    const req$ = isChange
      ? this.service.changeTrainer(customer.id, { trainerProfileId: trainer.id, note })
      : this.service.assignTrainer({
          customerRecordId: customer.id,
          trainerProfileId: trainer.id,
          note,
          startDate: this.assignStartDate() || null,
          confirmMembershipEndsBeforePeriod
        });

    req$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: assignment => {
        this.isSubmitting.set(false);
        this.assignConfirmMessage.set('');
        const periodText = formatAssignmentPeriod(assignment.startDate, assignment.periodEndDate);
        this.successMessage.set(
          isChange
            ? `Changed ${customer.fullName}'s trainer to ${trainer.fullName}${periodText}.`
            : `Assigned ${trainer.fullName} to ${customer.fullName}${periodText}.`
        );
        this.closeAssignModal();
        this.loadImmediate();
      },
      error: (response: HttpErrorResponse) => {
        this.isSubmitting.set(false);
        const detail = response.error?.detail ?? '';
        if (!confirmMembershipEndsBeforePeriod && isMembershipEndsBeforePeriodError(response.status, detail)) {
          this.assignConfirmMessage.set(detail);
          return;
        }
        this.assignConfirmMessage.set('');
        this.assignError.set(
          detail || "We couldn't save the trainer assignment. Please try again."
        );
      }
    });
  }

  private currentQuery(): ReceptionTrainerQuery {
    return {
      search: this.searchQuery().trim(),
      specialty: this.specialtyFilter().trim(),
      dayOfWeek: this.dayFilter(),
      gender: this.genderFilter(),
      sort: this.fewestFirst() ? 'fewestClients' : '',
      includeInactive: this.statusFilter() !== 'active'
    };
  }

  private emitFilters() {
    this.filter$.next({ query: this.currentQuery() });
  }

  private loadSpecialties() {
    this.specialtiesError.set(false);
    this.service
      .getSpecialties()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: items => {
          this.specialties.set(items);
        },
        error: () => {
          this.specialtiesError.set(true);
        }
      });
  }

  private loadImmediate() {
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.service
      .getTrainers(this.currentQuery())
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: items => {
          this.trainers.set(items);
          this.isLoading.set(false);
        },
        error: () => {
          this.errorMessage.set("We couldn't load trainers. Please try again.");
          this.isLoading.set(false);
        }
      });
  }
}
