import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { debounceTime, distinctUntilChanged, map } from 'rxjs/operators';

import {
  FollowUpItem,
  FollowUpSummary,
  FollowUpTab,
  FollowUpsService
} from './follow-ups.service';
import { CustomerSearchResult } from './receptionist.service';
import { SellMembership } from './sell-membership';

const DATE_FORMATTER = new Intl.DateTimeFormat(undefined, {
  weekday: 'short',
  month: 'short',
  day: 'numeric',
  year: 'numeric'
});

function parseLocalDate(isoDate: string): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(isoDate);
  if (!match) return null;
  return new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
}

@Component({
  selector: 'app-follow-ups-page',
  imports: [ReactiveFormsModule, SellMembership],
  templateUrl: './follow-ups-page.html',
  styleUrl: './follow-ups-page.css'
})
export class FollowUpsPage implements OnInit {
  private followUpsService = inject(FollowUpsService);
  private destroyRef = inject(DestroyRef);

  protected readonly pageSize = 10;
  protected readonly skeletonRows = [1, 2, 3, 4];

  protected readonly activeTab = signal<FollowUpTab>('expiringSoon');
  protected readonly searchControl = new FormControl('', { nonNullable: true });
  private readonly searchQuery = signal('');

  protected readonly summary = signal<FollowUpSummary | null>(null);
  protected readonly isLoadingSummary = signal(true);

  protected readonly page = signal(1);
  protected readonly items = signal<FollowUpItem[]>([]);
  protected readonly totalCount = signal(0);
  protected readonly isLoading = signal(true);
  protected readonly error = signal('');
  protected readonly updatedJustNow = signal(false);

  protected readonly copiedCustomerId = signal<number | null>(null);
  protected readonly copyMessage = signal('');
  private copyTimer: ReturnType<typeof setTimeout> | null = null;
  private updatedTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly renewCustomer = signal<CustomerSearchResult | null>(null);

  protected readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalCount() / this.pageSize))
  );

  ngOnInit() {
    this.loadSummary();
    this.loadList(1);

    this.searchControl.valueChanges
      .pipe(
        map(v => v.trim()),
        debounceTime(300),
        distinctUntilChanged(),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(query => {
        this.searchQuery.set(query);
        this.loadList(1);
      });

    this.destroyRef.onDestroy(() => {
      if (this.copyTimer) clearTimeout(this.copyTimer);
      if (this.updatedTimer) clearTimeout(this.updatedTimer);
    });
  }

  protected setTab(tab: FollowUpTab) {
    if (this.activeTab() === tab) return;
    this.activeTab.set(tab);
    this.loadList(1);
  }

  protected refresh() {
    this.loadSummary();
    this.loadList(this.page(), true);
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

  protected formatDate(iso: string): string {
    const dt = parseLocalDate(iso);
    return dt ? DATE_FORMATTER.format(dt) : iso;
  }

  protected telHref(phone: string): string {
    const cleaned = phone.replace(/[^\d+]/g, '');
    return `tel:${cleaned}`;
  }

  protected badgeLabel(item: FollowUpItem): string {
    const n = item.daysLeftOrAgo;
    if (this.activeTab() === 'recentlyExpired') {
      return n === 1 ? 'Ended 1 day ago' : `Ended ${n} days ago`;
    }
    if (n === 0) return 'Ends today';
    return n === 1 ? '1 day left' : `${n} days left`;
  }

  protected isUrgent(item: FollowUpItem): boolean {
    return this.activeTab() === 'expiringSoon' && item.daysLeftOrAgo <= 3;
  }

  protected async copyPhone(item: FollowUpItem) {
    if (this.copyTimer) clearTimeout(this.copyTimer);
    try {
      if (navigator?.clipboard?.writeText) {
        await navigator.clipboard.writeText(item.phone);
      } else {
        throw new Error('Clipboard unavailable');
      }
      this.copiedCustomerId.set(item.customerRecordId);
      this.copyMessage.set('Copied');
    } catch {
      this.copiedCustomerId.set(item.customerRecordId);
      this.copyMessage.set('Could not copy phone. Select and copy it manually.');
    }

    this.copyTimer = setTimeout(() => {
      this.copiedCustomerId.set(null);
      this.copyMessage.set('');
    }, 2500);
  }

  protected openRenew(item: FollowUpItem) {
    this.renewCustomer.set({
      id: item.customerRecordId,
      fullName: item.fullName,
      phone: item.phone,
      email: item.email,
      hasAccount: item.hasAccount
    });
  }

  protected closeRenew() {
    this.renewCustomer.set(null);
  }

  protected onRenewSold() {
    this.renewCustomer.set(null);
    this.loadSummary();
    this.loadList(this.page(), true);
  }

  private markUpdatedJustNow() {
    if (this.updatedTimer) clearTimeout(this.updatedTimer);
    this.updatedJustNow.set(true);
    this.updatedTimer = setTimeout(() => {
      this.updatedJustNow.set(false);
    }, 4000);
  }

  private loadSummary() {
    this.isLoadingSummary.set(true);
    this.followUpsService.getSummary().subscribe({
      next: s => {
        this.summary.set(s);
        this.isLoadingSummary.set(false);
      },
      error: () => {
        this.isLoadingSummary.set(false);
      }
    });
  }

  protected loadList(page: number, showUpdated = false) {
    this.isLoading.set(true);
    this.error.set('');
    this.followUpsService
      .getPaged(this.activeTab(), this.searchQuery(), page, this.pageSize)
      .subscribe({
        next: res => {
          this.items.set(res.items);
          this.totalCount.set(res.totalCount);
          this.page.set(res.page);
          this.summary.set({
            expiringSoonCount: res.expiringSoonCount,
            recentlyExpiredCount: res.recentlyExpiredCount,
            expiringSoonDays: res.expiringSoonDays,
            expiredDays: res.expiredDays,
            today: res.today
          });
          this.isLoading.set(false);
          if (showUpdated) {
            this.markUpdatedJustNow();
          }
        },
        error: () => {
          this.error.set("We couldn't load follow-ups. Please try again.");
          this.isLoading.set(false);
        }
      });
  }
}
