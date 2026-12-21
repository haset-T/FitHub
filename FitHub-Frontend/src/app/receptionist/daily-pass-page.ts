import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { EMPTY, Subject, merge } from 'rxjs';
import { catchError, debounceTime, distinctUntilChanged, map, switchMap } from 'rxjs/operators';

import {
  DailyPassConfig,
  DailyPassFilter,
  DailyPassService,
  DeskDailyPassListItem,
  DeskDailyPassQuote,
  DeskDailyPassSummary,
  SellDailyPassResponse
} from './daily-pass.service';
import {
  CustomerSearchResult,
  PaymentMethod,
  ReceptionistService,
  classifyCustomerSearch
} from './receptionist.service';

interface DeskPassCustomer {
  id: number;
  fullName: string;
  phone: string;
}

interface DayTile {
  iso: string;
  weekday: string;
  dayNumber: string;
  monthShort: string;
  isToday: boolean;
  isPast: boolean;
  isTooFar: boolean;
}

const DATE_LONG_FORMATTER = new Intl.DateTimeFormat(undefined, {
  weekday: 'short',
  month: 'short',
  day: 'numeric',
  year: 'numeric'
});

const DATE_SHORT_FORMATTER = new Intl.DateTimeFormat(undefined, {
  month: 'short',
  day: 'numeric'
});

const DATE_CHIP_FORMATTER = new Intl.DateTimeFormat(undefined, {
  weekday: 'short',
  day: 'numeric',
  month: 'short'
});

const WEEKDAY_FORMATTER = new Intl.DateTimeFormat(undefined, {
  weekday: 'short'
});

const MONTH_SHORT_FORMATTER = new Intl.DateTimeFormat(undefined, {
  month: 'short'
});

function parseLocalDate(isoDate: string): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(isoDate);
  if (!match) return null;
  return new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
}

function addDaysIso(isoDate: string, days: number): string {
  const date = parseLocalDate(isoDate);
  if (!date) return isoDate;
  date.setDate(date.getDate() + days);
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

function getMondayStartIso(isoDate: string): string {
  const date = parseLocalDate(isoDate);
  if (!date) return isoDate;
  const day = date.getDay(); // 0 = Sun, 1 = Mon, ...
  const diffToMonday = day === 0 ? -6 : 1 - day;
  return addDaysIso(isoDate, diffToMonday);
}

function formatWeekRangeLabel(startIso: string, endIso: string): string {
  const start = parseLocalDate(startIso);
  const end = parseLocalDate(endIso);
  if (!start || !end) return `${startIso} - ${endIso}`;
  const startMonth = MONTH_SHORT_FORMATTER.format(start);
  const endMonth = MONTH_SHORT_FORMATTER.format(end);
  if (start.getMonth() === end.getMonth() && start.getFullYear() === end.getFullYear()) {
    return `${start.getDate()} - ${end.getDate()} ${endMonth}`;
  }
  return `${start.getDate()} ${startMonth} - ${end.getDate()} ${endMonth}`;
}

@Component({
  selector: 'app-daily-pass-page',
  imports: [ReactiveFormsModule, DecimalPipe],
  templateUrl: './daily-pass-page.html',
  styleUrl: './daily-pass-page.css'
})
export class DailyPassPage implements OnInit {
  private dailyPassService = inject(DailyPassService);
  private receptionistService = inject(ReceptionistService);
  private destroyRef = inject(DestroyRef);

  // Config
  protected readonly config = signal<DailyPassConfig | null>(null);
  protected readonly configError = signal('');
  protected readonly isLoadingConfig = signal(true);

  // Step 1: Customer search
  protected readonly searchControl = new FormControl('', { nonNullable: true });
  private readonly submitSearch$ = new Subject<string>();
  protected readonly searchResults = signal<CustomerSearchResult[]>([]);
  protected readonly isSearching = signal(false);
  protected readonly searchHint = signal('');
  protected readonly searchError = signal('');
  protected readonly searchNotFound = signal(false);
  protected readonly selectedCustomer = signal<DeskPassCustomer | null>(null);
  protected readonly existingDates = signal<string[]>([]);
  protected readonly isLoadingExistingDates = signal(false);

  // Step 2: Date strip & quote
  protected readonly weekOffset = signal(0);
  protected readonly selectedDates = signal<string[]>([]);
  protected readonly limitMessage = signal('');
  protected readonly quote = signal<DeskDailyPassQuote | null>(null);
  protected readonly isLoadingQuote = signal(false);
  protected readonly quoteError = signal('');
  private quoteSeq = 0;

  // Step 3: Payment & submit
  protected readonly paymentMethod = signal<PaymentMethod>(0);
  protected readonly isSelling = signal(false);
  protected readonly sellError = signal('');
  protected readonly saleResult = signal<SellDailyPassResponse | null>(null);

  // Summary
  protected readonly summary = signal<DeskDailyPassSummary | null>(null);
  protected readonly isLoadingSummary = signal(true);

  // List
  protected readonly pageSize = 10;
  protected readonly listFilter = signal<DailyPassFilter>('today');
  protected readonly listSearchControl = new FormControl('', { nonNullable: true });
  private readonly listSearchQuery = signal('');
  protected readonly page = signal(1);
  protected readonly items = signal<DeskDailyPassListItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoadingList = signal(true);
  protected readonly listError = signal('');
  protected readonly skeletonRows = [1, 2, 3, 4];

  protected readonly filterChips: { key: DailyPassFilter; label: string }[] = [
    { key: 'today', label: 'Today' },
    { key: 'upcoming', label: 'Upcoming' },
    { key: 'past', label: 'Past' }
  ];

  protected readonly maxAllowedDate = computed(() => {
    const cfg = this.config();
    if (!cfg) return '';
    return addDaysIso(cfg.today, Math.max(0, cfg.windowDays - 1));
  });

  protected readonly currentWeekStart = computed(() => {
    const cfg = this.config();
    if (!cfg) return '';
    return addDaysIso(cfg.today, this.weekOffset() * 7);
  });

  protected readonly canGoPrevWeek = computed(() => this.weekOffset() > 0);

  protected readonly canGoNextWeek = computed(() => {
    const start = this.currentWeekStart();
    const max = this.maxAllowedDate();
    if (!start || !max) return false;
    return addDaysIso(start, 7) <= max;
  });

  protected readonly weekLabel = computed(() => {
    const start = this.currentWeekStart();
    if (!start) return '';
    return formatWeekRangeLabel(start, addDaysIso(start, 6));
  });

  protected readonly maxDatesPerSale = computed(() =>
    this.config()?.maxDatesPerSale ?? 0
  );

  protected readonly isLimitReached = computed(() => {
    const max = this.maxDatesPerSale();
    return max > 0 && this.selectedDates().length >= max;
  });

  protected readonly dayTiles = computed<DayTile[]>(() => {
    const cfg = this.config();
    const weekStart = this.currentWeekStart();
    const maxDate = this.maxAllowedDate();
    if (!cfg || !weekStart || !maxDate) return [];
    const tiles: DayTile[] = [];
    for (let i = 0; i < 7; i++) {
      const iso = addDaysIso(weekStart, i);
      const dt = parseLocalDate(iso);
      if (!dt) continue;
      tiles.push({
        iso,
        weekday: WEEKDAY_FORMATTER.format(dt),
        dayNumber: String(dt.getDate()),
        monthShort: MONTH_SHORT_FORMATTER.format(dt),
        isToday: iso === cfg.today,
        isPast: iso < cfg.today,
        isTooFar: iso > maxDate
      });
    }
    return tiles;
  });

  protected readonly orderedSelectedDates = computed(() =>
    [...this.selectedDates()].sort()
  );

  protected readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalCount() / this.pageSize))
  );

  protected readonly canSell = computed(() =>
    !!this.selectedCustomer() &&
    this.selectedDates().length > 0 &&
    !this.isSelling() &&
    !this.isLoadingConfig() &&
    !this.configError()
  );

  ngOnInit() {
    this.loadConfig();
    this.loadSummary();
    this.loadList(1);

    const stateCustomer = (history.state as { customer?: Partial<CustomerSearchResult> } | null)?.customer;
    if (
      stateCustomer &&
      typeof stateCustomer.id === 'number' &&
      typeof stateCustomer.fullName === 'string' &&
      typeof stateCustomer.phone === 'string'
    ) {
      this.selectCustomer({
        id: stateCustomer.id,
        fullName: stateCustomer.fullName,
        phone: stateCustomer.phone
      });
    }

    const typed$ = this.searchControl.valueChanges.pipe(
      map(v => v.trim()),
      debounceTime(300)
    );

    merge(typed$, this.submitSearch$)
      .pipe(
        distinctUntilChanged(),
        switchMap(query => {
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
            catchError(() => {
              this.searchError.set('Could not search customers. Please try again.');
              this.isSearching.set(false);
              return EMPTY;
            })
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(results => {
        this.isSearching.set(false);
        this.searchResults.set(results);
        this.searchNotFound.set(results.length === 0);
      });

    this.listSearchControl.valueChanges
      .pipe(
        map(v => v.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(query => {
        this.listSearchQuery.set(query);
        this.loadList(1);
      });
  }

  protected triggerCustomerSearch() {
    this.submitSearch$.next(this.searchControl.value.trim());
  }

  protected selectCustomer(customer: DeskPassCustomer) {
    this.selectedCustomer.set(customer);
    this.searchResults.set([]);
    this.searchNotFound.set(false);
    this.searchHint.set('');
    this.searchError.set('');
    this.saleResult.set(null);
    this.sellError.set('');
    this.selectedDates.set([]);
    this.weekOffset.set(0);
    this.quote.set(null);
    this.limitMessage.set('');
    this.loadCustomerDates(customer.id);
  }

  protected clearCustomer() {
    this.selectedCustomer.set(null);
    this.existingDates.set([]);
    this.selectedDates.set([]);
    this.weekOffset.set(0);
    this.quote.set(null);
    this.limitMessage.set('');
    this.sellError.set('');
    this.saleResult.set(null);
    this.searchControl.setValue('');
    this.searchResults.set([]);
  }

  protected previousWeek() {
    if (this.canGoPrevWeek()) {
      this.weekOffset.update(offset => Math.max(0, offset - 1));
    }
  }

  protected nextWeek() {
    if (this.canGoNextWeek()) {
      this.weekOffset.update(offset => offset + 1);
    }
  }

  protected hasPassOnDate(iso: string): boolean {
    return this.existingDates().includes(iso);
  }

  protected isDateSelected(iso: string): boolean {
    return this.selectedDates().includes(iso);
  }

  protected toggleDate(iso: string) {
    const cfg = this.config();
    const maxDate = this.maxAllowedDate();
    if (
      !this.selectedCustomer() ||
      !cfg ||
      iso < cfg.today ||
      iso > maxDate ||
      this.hasPassOnDate(iso)
    ) {
      return;
    }

    const current = this.selectedDates();
    const maxDates = this.maxDatesPerSale();
    if (maxDates <= 0) {
      return;
    }

    if (current.includes(iso)) {
      this.selectedDates.set(current.filter(d => d !== iso));
      this.limitMessage.set('');
      this.sellError.set('');
      this.refreshQuote();
      return;
    }

    if (current.length >= maxDates) {
      return;
    }

    this.selectedDates.set([...current, iso]);
    this.limitMessage.set('');
    this.sellError.set('');
    this.refreshQuote();
  }

  protected removeDate(iso: string) {
    this.selectedDates.set(this.selectedDates().filter(d => d !== iso));
    this.limitMessage.set('');
    this.refreshQuote();
  }

  protected setPaymentMethod(method: PaymentMethod) {
    this.paymentMethod.set(method);
  }

  protected submitSale() {
    const customer = this.selectedCustomer();
    const dates = this.orderedSelectedDates();
    if (!customer || dates.length === 0 || this.isSelling()) {
      return;
    }

    this.isSelling.set(true);
    this.sellError.set('');

    this.dailyPassService
      .sell({
        customerRecordId: customer.id,
        dates,
        paymentMethod: this.paymentMethod()
      })
      .subscribe({
        next: response => {
          this.isSelling.set(false);
          this.saleResult.set(response);
          this.selectedDates.set([]);
          this.quote.set(null);
          this.limitMessage.set('');
          this.loadCustomerDates(customer.id);
          this.loadSummary();
          this.loadList(1);
        },
        error: (err: HttpErrorResponse) => {
          this.isSelling.set(false);
          const detail = err.error?.detail;
          this.sellError.set(
            typeof detail === 'string' && detail.trim()
              ? detail
              : 'Could not complete the sale. Please try again.'
          );
        }
      });
  }

  protected sellAnotherForSameCustomer() {
    this.saleResult.set(null);
    this.sellError.set('');
    this.selectedDates.set([]);
    this.weekOffset.set(0);
    this.quote.set(null);
    this.limitMessage.set('');
    const customer = this.selectedCustomer();
    if (customer) {
      this.loadCustomerDates(customer.id);
    }
  }

  protected startNewCustomer() {
    this.clearCustomer();
  }

  protected setListFilter(filter: DailyPassFilter) {
    if (this.listFilter() === filter) return;
    this.listFilter.set(filter);
    this.loadList(1);
  }

  protected previousPage() {
    if (this.page() > 1) {
      this.loadList(this.page() - 1);
    }
  }

  protected nextPage() {
    if (this.page() < this.totalPages()) {
      this.loadList(this.page() + 1);
    }
  }

  protected refreshAll() {
    this.loadConfig();
    this.loadSummary();
    this.loadList(this.page());
  }

  protected formatDateLong(iso: string): string {
    const dt = parseLocalDate(iso);
    return dt ? DATE_LONG_FORMATTER.format(dt) : iso;
  }

  protected formatDateShort(iso: string): string {
    const dt = parseLocalDate(iso);
    return dt ? DATE_SHORT_FORMATTER.format(dt) : iso;
  }

  protected formatDateChip(iso: string): string {
    const dt = parseLocalDate(iso);
    return dt ? DATE_CHIP_FORMATTER.format(dt) : iso;
  }

  protected statusKey(status: string): string {
    const lower = status.toLowerCase();
    if (lower.includes('today')) return 'today';
    if (lower.includes('upcoming')) return 'upcoming';
    return 'past';
  }

  private loadConfig() {
    this.isLoadingConfig.set(true);
    this.configError.set('');
    this.dailyPassService.getConfig().subscribe({
      next: cfg => {
        this.config.set(cfg);
        this.isLoadingConfig.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.isLoadingConfig.set(false);
        this.configError.set(
          err.error?.detail || 'Daily pass is currently unavailable.'
        );
      }
    });
  }

  private loadCustomerDates(customerId: number) {
    this.isLoadingExistingDates.set(true);
    this.dailyPassService.getCustomerDates(customerId).subscribe({
      next: res => {
        this.existingDates.set(res.dates);
        this.isLoadingExistingDates.set(false);
      },
      error: () => {
        this.existingDates.set([]);
        this.isLoadingExistingDates.set(false);
      }
    });
  }

  private refreshQuote() {
    const dates = this.orderedSelectedDates();
    const seq = ++this.quoteSeq;
    this.quoteError.set('');

    if (dates.length === 0) {
      this.quote.set(null);
      this.isLoadingQuote.set(false);
      return;
    }

    this.isLoadingQuote.set(true);
    this.dailyPassService.getQuote(dates).subscribe({
      next: q => {
        if (seq !== this.quoteSeq) return;
        this.quote.set(q);
        this.isLoadingQuote.set(false);
      },
      error: (err: HttpErrorResponse) => {
        if (seq !== this.quoteSeq) return;
        this.quote.set(null);
        this.isLoadingQuote.set(false);
        this.quoteError.set(
          err.error?.detail || 'Could not calculate total.'
        );
      }
    });
  }

  protected loadSummary() {
    this.isLoadingSummary.set(true);
    this.dailyPassService.getSummary().subscribe({
      next: s => {
        this.summary.set(s);
        this.isLoadingSummary.set(false);
      },
      error: () => {
        this.isLoadingSummary.set(false);
      }
    });
  }

  protected loadList(page: number) {
    this.isLoadingList.set(true);
    this.listError.set('');
    this.dailyPassService
      .getPaged(this.listFilter(), this.listSearchQuery(), page, this.pageSize)
      .subscribe({
        next: res => {
          this.items.set(res.items);
          this.totalCount.set(res.totalCount);
          this.page.set(res.page);
          this.isLoadingList.set(false);
        },
        error: () => {
          this.listError.set("We couldn't load daily passes. Please try again.");
          this.isLoadingList.set(false);
        }
      });
  }
}
