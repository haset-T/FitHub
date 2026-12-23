import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { EMPTY, Subject, catchError, debounceTime, distinctUntilChanged, of, switchMap } from 'rxjs';

import {
  CustomerSearchResult,
  ReceptionistService,
  classifyCustomerSearch
} from './receptionist.service';
import {
  FreezeMembershipInfo,
  FrozenMemberItem,
  MembershipFreezeService,
  ReceptionFreezeSummary,
  UpcomingFreezeItem
} from './membership-freeze.service';

@Component({
  selector: 'app-freezing-page',
  imports: [FormsModule],
  templateUrl: './freezing-page.html',
  styleUrl: './freezing-page.css'
})
export class FreezingPage implements OnInit {
  private freezeService = inject(MembershipFreezeService);
  private customerService = inject(ReceptionistService);
  private destroyRef = inject(DestroyRef);

  protected readonly summary = signal<ReceptionFreezeSummary>({
    currentlyFrozen: 0,
    returningWithin3Days: 0,
    startedThisMonth: 0,
    upcomingCount: 0
  });
  protected readonly activeListTab = signal<'frozen' | 'upcoming'>('frozen');
  protected readonly frozenMembers = signal<FrozenMemberItem[]>([]);
  protected readonly upcomingFreezes = signal<UpcomingFreezeItem[]>([]);
  protected readonly isLoadingList = signal(true);
  protected readonly listError = signal('');
  protected readonly successMessage = signal('');

  // Customer search state
  protected readonly searchQuery = signal('');
  protected readonly searchResults = signal<CustomerSearchResult[]>([]);
  protected readonly isSearching = signal(false);
  protected readonly searchHint = signal('');
  protected readonly searchError = signal('');
  protected readonly searchNotFound = signal(false);

  // Selected customer freeze summary state
  protected readonly selectedCustomer = signal<CustomerSearchResult | null>(null);
  protected readonly selectedInfo = signal<FreezeMembershipInfo | null>(null);
  protected readonly isLoadingSelected = signal(false);
  protected readonly selectedError = signal('');

  // Freeze modal state
  protected readonly freezeTarget = signal<FreezeMembershipInfo | null>(null);
  protected readonly freezeStartDate = signal<string>('');
  protected readonly freezeEndDate = signal<string>('');
  protected readonly freezeDays = signal<number>(3);
  protected readonly freezeReason = signal('');
  protected readonly trainerFreezeConfirmMessage = signal('');
  protected readonly isSubmittingFreeze = signal(false);
  protected readonly freezeError = signal('');

  // Unfreeze / Cancel confirm modal state
  protected readonly unfreezeTarget = signal<{
    membershipId: number;
    freezeId?: number;
    isCancel?: boolean;
    customerName: string;
    membershipEndDate: string;
    freezeStartDate: string;
    plannedDays: number;
  } | null>(null);
  protected readonly isSubmittingUnfreeze = signal(false);
  protected readonly unfreezeError = signal('');

  private lastTriggerEl: HTMLElement | null = null;
  private readonly customerSearch$ = new Subject<string>();

  protected readonly quickChips = computed(() => {
    const target = this.freezeTarget();
    if (!target) return [];
    const min = target.minFreezeDays || 3;
    return [3, 7, 14].filter(d => d >= min && d <= target.freezeDaysRemaining);
  });

  protected readonly freezeDaysError = computed(() => {
    const target = this.freezeTarget();
    if (!target) return '';
    const min = target.minFreezeDays || 3;
    const d = Number(this.freezeDays());
    if (!Number.isInteger(d) || d < min) {
      return `Minimum freeze length is ${min} days.`;
    }
    if (d > target.freezeDaysRemaining) {
      return `Maximum available is ${target.freezeDaysRemaining} days.`;
    }
    return '';
  });

  protected readonly previewNewEndDate = computed(() => {
    const target = this.freezeTarget();
    if (!target || this.freezeDaysError()) return '';
    return this.addDays(target.endDate, Number(this.freezeDays()));
  });

  protected readonly unfreezePreview = computed(() => {
    const target = this.unfreezeTarget();
    if (!target) return null;
    const today = this.localTodayIso();
    const used = target.isCancel
      ? 0
      : Math.max(0, this.daysBetween(target.freezeStartDate, today));
    const returned = Math.max(0, target.plannedDays - used);
    const newEnd = this.addDays(target.membershipEndDate, -returned);
    return { used, returned, newEnd };
  });

  ngOnInit() {
    this.customerSearch$
      .pipe(
        debounceTime(300),
        distinctUntilChanged(),
        switchMap(raw => {
          this.searchResults.set([]);
          this.searchNotFound.set(false);
          this.searchHint.set('');
          this.searchError.set('');

          const parsed = classifyCustomerSearch(raw);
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
          return this.customerService.searchCustomers(parsed.value).pipe(
            catchError((response: HttpErrorResponse) => {
              this.searchError.set(
                response.error?.detail ?? "We couldn't search customers. Please try again."
              );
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

    this.loadFreezes();
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.freezeTarget() && !this.isSubmittingFreeze()) {
      this.closeFreezeModal();
    } else if (this.unfreezeTarget() && !this.isSubmittingUnfreeze()) {
      this.closeUnfreezeModal();
    }
  }

  protected setListTab(tab: 'frozen' | 'upcoming') {
    this.activeListTab.set(tab);
  }

  protected onTabKeydown(event: KeyboardEvent, current: 'frozen' | 'upcoming') {
    if (event.key === 'ArrowRight' || event.key === 'ArrowLeft') {
      event.preventDefault();
      this.activeListTab.set(current === 'frozen' ? 'upcoming' : 'frozen');
    }
  }

  protected refresh() {
    this.loadFreezes();
    const customer = this.selectedCustomer();
    if (customer) {
      this.loadCustomerSummary(customer);
    }
  }

  protected onSearchChange(value: string) {
    this.searchQuery.set(value);
    this.customerSearch$.next(value.trim());
  }

  protected selectCustomer(customer: CustomerSearchResult) {
    this.selectedCustomer.set(customer);
    this.searchResults.set([]);
    this.loadCustomerSummary(customer);
  }

  protected clearSelectedCustomer() {
    this.selectedCustomer.set(null);
    this.selectedInfo.set(null);
    this.selectedError.set('');
  }

  protected openFreezeModal(info: FreezeMembershipInfo, event: Event) {
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.freezeTarget.set(info);
    const min = info.minFreezeDays || 3;
    const today = this.localTodayIso();
    this.freezeStartDate.set(today);
    this.freezeEndDate.set(this.addDays(today, min));
    this.freezeDays.set(min);
    this.freezeReason.set('');
    this.freezeError.set('');
    this.successMessage.set('');
  }

  protected closeFreezeModal() {
    this.freezeTarget.set(null);
    this.freezeError.set('');
    this.isSubmittingFreeze.set(false);
    this.restoreFocus();
  }

  protected cancelTrainerFreezeConfirm() {
    this.trainerFreezeConfirmMessage.set('');
  }

  protected confirmFreeze(confirmTrainerNotFrozen = false) {
    const target = this.freezeTarget();
    if (!target || this.isSubmittingFreeze() || this.freezeDaysError()) {
      return;
    }

    const reason = this.freezeReason().trim() || null;
    if (reason && reason.length > 300) {
      this.freezeError.set('Reason must be at most 300 characters.');
      return;
    }

    this.isSubmittingFreeze.set(true);
    this.freezeError.set('');

    this.freezeService
      .freezeMembership(target.id, {
        days: Number(this.freezeDays()),
        reason,
        startDate: this.freezeStartDate() || null,
        endDate: this.freezeEndDate() || null,
        confirmTrainerNotFrozen
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: updated => {
          this.isSubmittingFreeze.set(false);
          this.trainerFreezeConfirmMessage.set('');
          this.selectedInfo.set(updated);
          const today = this.localTodayIso();
          const bookedFuture = !!this.freezeStartDate() && this.freezeStartDate() > today;
          if (bookedFuture) {
            this.activeListTab.set('upcoming');
          }
          this.successMessage.set(
            `Froze ${updated.customerFullName}'s membership for ${this.freezeDays()} days.`
          );
          this.closeFreezeModal();
          this.loadFreezes();
        },
        error: (response: HttpErrorResponse) => {
          this.isSubmittingFreeze.set(false);
          const detail = response.error?.detail ?? '';
          if (response.status === 409 && !confirmTrainerNotFrozen && detail.includes('will NOT be frozen')) {
            this.trainerFreezeConfirmMessage.set(detail);
            return;
          }
          this.trainerFreezeConfirmMessage.set('');
          this.freezeError.set(
            detail || "We couldn't freeze this membership. Please try again."
          );
        }
      });
  }

  protected openUnfreezeFromInfo(info: FreezeMembershipInfo, event: Event) {
    if (!info.activeFreeze) return;
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.unfreezeTarget.set({
      membershipId: info.id,
      customerName: info.customerFullName,
      membershipEndDate: info.endDate,
      freezeStartDate: info.activeFreeze.startDate,
      plannedDays: info.activeFreeze.plannedDays
    });
    this.unfreezeError.set('');
    this.successMessage.set('');
  }

  protected openUnfreezeFromList(item: FrozenMemberItem, event: Event) {
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.unfreezeTarget.set({
      membershipId: item.membershipId,
      customerName: item.customerFullName,
      membershipEndDate: item.membershipEndDate,
      freezeStartDate: item.freezeStartDate,
      plannedDays: item.plannedDays
    });
    this.unfreezeError.set('');
    this.successMessage.set('');
  }

  protected openCancelFromUpcoming(item: UpcomingFreezeItem, event: Event) {
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.unfreezeTarget.set({
      membershipId: item.membershipId,
      freezeId: item.freezeId,
      isCancel: true,
      customerName: item.customerFullName,
      membershipEndDate: item.membershipEndDate,
      freezeStartDate: item.freezeStartDate,
      plannedDays: item.plannedDays
    });
    this.unfreezeError.set('');
    this.successMessage.set('');
  }

  protected openCancelFromHistory(
    info: FreezeMembershipInfo,
    freezeId: number,
    freezeStartDate: string,
    plannedDays: number,
    event: Event
  ) {
    this.lastTriggerEl = event.currentTarget as HTMLElement | null;
    this.unfreezeTarget.set({
      membershipId: info.id,
      freezeId,
      isCancel: true,
      customerName: info.customerFullName,
      membershipEndDate: info.endDate,
      freezeStartDate,
      plannedDays
    });
    this.unfreezeError.set('');
    this.successMessage.set('');
  }

  protected unfreezeAvailableDate(info: FreezeMembershipInfo): string | null {
    if (!info.activeFreeze) return null;
    const min = info.minFreezeDays || 3;
    const today = this.localTodayIso();
    const used = Math.max(0, this.daysBetween(info.activeFreeze.startDate, today));
    if (used > 0 && used < min) {
      return this.addDays(info.activeFreeze.startDate, min);
    }
    return null;
  }

  protected closeUnfreezeModal() {
    this.unfreezeTarget.set(null);
    this.unfreezeError.set('');
    this.isSubmittingUnfreeze.set(false);
    this.restoreFocus();
  }

  protected confirmUnfreeze() {
    const target = this.unfreezeTarget();
    if (!target || this.isSubmittingUnfreeze()) {
      return;
    }

    this.isSubmittingUnfreeze.set(true);
    this.unfreezeError.set('');

    const req$ = target.isCancel && target.freezeId
      ? this.freezeService.cancelFreeze(target.freezeId)
      : this.freezeService.unfreezeMembership(target.membershipId);

    req$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: updated => {
          this.isSubmittingUnfreeze.set(false);
          if (this.selectedInfo()?.id === updated.id) {
            this.selectedInfo.set(updated);
          }
          this.successMessage.set(
            target.isCancel
              ? `Cancelled booked freeze for ${updated.customerFullName}.`
              : `Unfroze ${updated.customerFullName}'s membership.`
          );
          this.closeUnfreezeModal();
          this.loadFreezes();
        },
        error: (response: HttpErrorResponse) => {
          this.isSubmittingUnfreeze.set(false);
          this.unfreezeError.set(
            response.error?.detail ??
              (target.isCancel
                ? "We couldn't cancel this freeze. Please try again."
                : "We couldn't unfreeze this membership. Please try again.")
          );
        }
      });
  }

  protected onFreezeStartChange(value: string) {
    this.freezeStartDate.set(value);
    if (value && this.freezeEndDate()) {
      const diff = this.daysBetween(value, this.freezeEndDate());
      this.freezeDays.set(diff);
    }
  }

  protected onFreezeEndChange(value: string) {
    this.freezeEndDate.set(value);
    if (this.freezeStartDate() && value) {
      const diff = this.daysBetween(this.freezeStartDate(), value);
      this.freezeDays.set(diff);
    }
  }

  protected onQuickChipClick(days: number) {
    this.freezeDays.set(days);
    if (this.freezeStartDate()) {
      this.freezeEndDate.set(this.addDays(this.freezeStartDate(), days));
    }
  }

  protected balancePercent(used: number, allowed: number): number {
    if (allowed <= 0) return 0;
    return Math.min(100, Math.round((used / allowed) * 100));
  }

  protected freezeProgressPercent(item: FrozenMemberItem): number {
    if (item.plannedDays <= 0) return 0;
    const elapsed = Math.max(0, item.plannedDays - item.daysRemaining);
    return Math.min(100, Math.round((elapsed / item.plannedDays) * 100));
  }

  protected addDays(isoDate: string, days: number): string {
    const [y, m, d] = isoDate.split('-').map(Number);
    const dt = new Date(Date.UTC(y, m - 1, d + days));
    return dt.toISOString().slice(0, 10);
  }

  protected initials(fullName: string): string {
    const parts = fullName.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'M';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  private localTodayIso(): string {
    const now = new Date();
    const y = now.getFullYear();
    const m = String(now.getMonth() + 1).padStart(2, '0');
    const d = String(now.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }

  private daysBetween(startIso: string, endIso: string): number {
    const [sy, sm, sd] = startIso.split('-').map(Number);
    const [ey, em, ed] = endIso.split('-').map(Number);
    const s = Date.UTC(sy, sm - 1, sd);
    const e = Date.UTC(ey, em - 1, ed);
    return Math.round((e - s) / 86400000);
  }

  private restoreFocus() {
    const el = this.lastTriggerEl;
    this.lastTriggerEl = null;
    if (el) {
      setTimeout(() => el.focus(), 0);
    }
  }

  private loadFreezes() {
    this.isLoadingList.set(true);
    this.listError.set('');
    this.freezeService
      .getReceptionFreezes()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: res => {
          this.summary.set(res.summary);
          this.frozenMembers.set(res.frozenMembers);
          this.upcomingFreezes.set(res.upcomingFreezes ?? []);
          this.isLoadingList.set(false);
        },
        error: () => {
          this.listError.set("We couldn't load frozen memberships. Please try again.");
          this.isLoadingList.set(false);
        }
      });
  }

  private loadCustomerSummary(customer: CustomerSearchResult) {
    this.isLoadingSelected.set(true);
    this.selectedError.set('');
    this.selectedInfo.set(null);
    this.freezeService
      .getCustomerFreezeSummary(customer.id)
      .pipe(
        catchError(() => {
          this.selectedError.set("We couldn't load this customer's membership. Please try again.");
          this.isLoadingSelected.set(false);
          return of(undefined);
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(info => {
        if (info !== undefined) {
          this.selectedInfo.set(info);
          this.isLoadingSelected.set(false);
        }
      });
  }
}
