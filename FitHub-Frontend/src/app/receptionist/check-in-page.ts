import { DatePipe } from '@angular/common';
import {
  AfterViewInit,
  Component,
  ElementRef,
  HostListener,
  OnDestroy,
  OnInit,
  ViewChild,
  inject,
  signal
} from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  Subject,
  Subscription,
  catchError,
  debounceTime,
  distinctUntilChanged,
  of,
  switchMap,
  tap
} from 'rxjs';

import {
  CheckInItem,
  CheckInLookupItem,
  CheckInLookupStatus,
  CheckInService
} from './check-in.service';

@Component({
  selector: 'app-check-in-page',
  imports: [FormsModule, DatePipe],
  templateUrl: './check-in-page.html',
  styleUrl: './check-in-page.css'
})
export class CheckInPage implements OnInit, AfterViewInit, OnDestroy {
  private service = inject(CheckInService);
  private search$ = new Subject<string>();
  private searchSub?: Subscription;
  private successTimer?: ReturnType<typeof setTimeout>;
  private lastTriggerEl: HTMLElement | null = null;

  @ViewChild('searchInput') private searchInput?: ElementRef<HTMLInputElement>;

  protected readonly todayEthiopia = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Africa/Addis_Ababa',
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric'
  }).format(new Date());

  protected readonly searchQuery = signal('');
  protected readonly searchResults = signal<CheckInLookupItem[]>([]);
  protected readonly selected = signal<CheckInLookupItem | null>(null);
  protected readonly isSearching = signal(false);
  protected readonly searchError = signal('');
  protected readonly hasSearched = signal(false);

  protected readonly todayCount = signal(0);
  protected readonly todayList = signal<CheckInItem[]>([]);
  protected readonly isTodayLoading = signal(true);
  protected readonly todayError = signal('');

  protected readonly isSubmitting = signal(false);
  protected readonly actionError = signal('');
  protected readonly successMessage = signal('');

  protected readonly freezeModalItem = signal<CheckInLookupItem | null>(null);
  protected readonly undoModalItem = signal<CheckInItem | null>(null);
  protected readonly isUndoing = signal(false);
  protected readonly undoError = signal('');

  ngOnInit() {
    this.loadToday();

    this.searchSub = this.search$
      .pipe(
        debounceTime(250),
        distinctUntilChanged(),
        tap(q => {
          this.searchError.set('');
          this.actionError.set('');
          if (!q.trim()) {
            this.isSearching.set(false);
            this.hasSearched.set(false);
            this.searchResults.set([]);
            this.selected.set(null);
          } else {
            this.isSearching.set(true);
          }
        }),
        switchMap(q => {
          const trimmed = q.trim();
          if (!trimmed) {
            return of(null);
          }
          return this.service.lookup(trimmed, 10).pipe(
            catchError(() => {
              this.searchError.set("We couldn't search members right now. Please try again.");
              this.isSearching.set(false);
              return of(null);
            })
          );
        })
      )
      .subscribe(res => {
        if (!res) return;
        this.isSearching.set(false);
        this.hasSearched.set(true);
        this.searchResults.set(res.items);
        this.selected.set(res.items.length === 1 ? res.items[0] : null);
      });
  }

  ngAfterViewInit() {
    this.focusSearch();
  }

  ngOnDestroy() {
    this.searchSub?.unsubscribe();
    if (this.successTimer) clearTimeout(this.successTimer);
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.freezeModalItem()) {
      this.closeFreezeModal();
    } else if (this.undoModalItem()) {
      this.closeUndoModal();
    }
  }

  protected onSearchInput(value: string) {
    this.searchQuery.set(value);
    this.search$.next(value);
  }

  protected clearSearch() {
    this.searchQuery.set('');
    this.search$.next('');
    this.focusSearch();
  }

  protected retrySearch() {
    const q = this.searchQuery().trim();
    if (!q) return;
    this.searchError.set('');
    this.isSearching.set(true);
    this.service.lookup(q, 10).subscribe({
      next: res => {
        this.isSearching.set(false);
        this.hasSearched.set(true);
        this.searchResults.set(res.items);
        this.selected.set(res.items.length === 1 ? res.items[0] : null);
      },
      error: () => {
        this.isSearching.set(false);
        this.searchError.set("We couldn't search members right now. Please try again.");
      }
    });
  }

  protected selectMember(item: CheckInLookupItem) {
    this.selected.set(item);
    this.actionError.set('');
  }

  protected loadToday() {
    this.isTodayLoading.set(true);
    this.todayError.set('');
    this.service.getToday().subscribe({
      next: res => {
        this.todayCount.set(res.totalCount);
        this.todayList.set(res.items);
        this.isTodayLoading.set(false);
      },
      error: () => {
        this.todayError.set("We couldn't load today's check-ins. Please try again.");
        this.isTodayLoading.set(false);
      }
    });
  }

  protected checkIn(item: CheckInLookupItem) {
    if (this.isSubmitting()) return;
    this.isSubmitting.set(true);
    this.actionError.set('');

    this.service.create(item.customerRecordId, false).subscribe({
      next: res => {
        this.isSubmitting.set(false);
        this.onCheckInSuccess(res.checkIn, res.todayCount, false);
      },
      error: err => {
        this.isSubmitting.set(false);
        this.actionError.set(
          err?.error?.message || "Couldn't complete check-in. Please try again."
        );
      }
    });
  }

  protected openFreezeModal(item: CheckInLookupItem, event: Event) {
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.actionError.set('');
    this.freezeModalItem.set(item);
  }

  protected closeFreezeModal() {
    if (this.isSubmitting()) return;
    this.freezeModalItem.set(null);
    this.restoreFocus();
  }

  protected confirmEndFreezeAndCheckIn() {
    const item = this.freezeModalItem();
    if (!item || this.isSubmitting()) return;
    this.isSubmitting.set(true);
    this.actionError.set('');

    this.service.create(item.customerRecordId, true).subscribe({
      next: res => {
        this.isSubmitting.set(false);
        this.freezeModalItem.set(null);
        this.onCheckInSuccess(res.checkIn, res.todayCount, res.freezeEnded);
      },
      error: err => {
        this.isSubmitting.set(false);
        this.actionError.set(
          err?.error?.message || "Couldn't end freeze and check in. Please try again."
        );
      }
    });
  }

  protected openUndoModal(item: CheckInItem, event: Event) {
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.undoError.set('');
    this.undoModalItem.set(item);
  }

  protected closeUndoModal() {
    if (this.isUndoing()) return;
    this.undoModalItem.set(null);
    this.restoreFocus();
  }

  protected confirmUndo() {
    const item = this.undoModalItem();
    if (!item || this.isUndoing()) return;
    this.isUndoing.set(true);
    this.undoError.set('');

    this.service.undo(item.id).subscribe({
      next: res => {
        this.isUndoing.set(false);
        this.undoModalItem.set(null);
        this.todayCount.set(res.count);
        this.todayList.update(list => list.filter(x => x.id !== item.id));
        if (this.searchQuery().trim()) {
          this.retrySearch();
        }
        this.restoreFocus();
      },
      error: err => {
        this.isUndoing.set(false);
        this.undoError.set(err?.error?.message || "Couldn't undo check-in. Please try again.");
      }
    });
  }

  protected statusTone(status: CheckInLookupStatus): 'ok' | 'frozen' | 'warn' | 'bad' {
    switch (status) {
      case 'Eligible':
        return 'ok';
      case 'Frozen':
        return 'frozen';
      case 'NotStarted':
      case 'AlreadyCheckedIn':
        return 'warn';
      case 'Expired':
      case 'NoAccess':
      default:
        return 'bad';
    }
  }

  protected statusLabel(status: CheckInLookupStatus): string {
    switch (status) {
      case 'Eligible':
        return 'Can enter';
      case 'Frozen':
        return 'Frozen';
      case 'NotStarted':
        return 'Starts later';
      case 'AlreadyCheckedIn':
        return 'Already checked in';
      case 'Expired':
        return 'Expired';
      case 'NoAccess':
      default:
        return 'No access';
    }
  }

  protected initials(name: string): string {
    const parts = name.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return '?';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  private onCheckInSuccess(checkIn: CheckInItem, count: number, freezeEnded: boolean) {
    this.todayCount.set(count);
    this.todayList.update(list => [checkIn, ...list]);
    this.successMessage.set(
      freezeEnded
        ? `${checkIn.fullName} — freeze ended & checked in.`
        : `${checkIn.fullName} checked in!`
    );
    if (this.successTimer) clearTimeout(this.successTimer);
    this.successTimer = setTimeout(() => this.successMessage.set(''), 4000);

    this.searchQuery.set('');
    this.searchResults.set([]);
    this.selected.set(null);
    this.hasSearched.set(false);
    this.focusSearch();
  }

  private focusSearch() {
    setTimeout(() => this.searchInput?.nativeElement.focus(), 0);
  }

  private restoreFocus() {
    setTimeout(() => this.lastTriggerEl?.focus(), 0);
  }
}
