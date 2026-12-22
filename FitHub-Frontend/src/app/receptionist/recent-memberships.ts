import { Component, OnInit, computed, inject, signal } from '@angular/core';

import { RecentMembership } from './recent-membership';
import { CustomerSearchResult, ReceptionistService } from './receptionist.service';
import { SellMembership } from './sell-membership';

export type StatusFilter = 'all' | 'active' | 'frozen' | 'scheduled' | 'expired' | 'cancelled';

const STATUS_LABELS: Record<number, string> = {
  0: 'Active',
  1: 'Expired',
  2: 'Cancelled',
  3: 'Scheduled'
};

const STATUS_KEYS: Record<number, Exclude<StatusFilter, 'all'>> = {
  0: 'active',
  1: 'expired',
  2: 'cancelled',
  3: 'scheduled'
};

const DATE_FORMATTER = new Intl.DateTimeFormat(undefined, {
  month: 'short',
  day: 'numeric',
  year: 'numeric'
});

const TIME_FORMATTER = new Intl.DateTimeFormat(undefined, {
  hour: 'numeric',
  minute: '2-digit'
});

function parseLocalDate(isoDate: string): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(isoDate);
  if (!match) {
    return null;
  }
  const year = Number(match[1]);
  const month = Number(match[2]) - 1;
  const day = Number(match[3]);
  return new Date(year, month, day);
}

function diffDaysFromToday(isoDate: string): number | null {
  const target = parseLocalDate(isoDate);
  if (!target) {
    return null;
  }
  const now = new Date();
  const today = new Date(now.getFullYear(), now.getMonth(), now.getDate());
  const msPerDay = 24 * 60 * 60 * 1000;
  return Math.round((target.getTime() - today.getTime()) / msPerDay);
}

@Component({
  selector: 'app-recent-memberships',
  imports: [SellMembership],
  templateUrl: './recent-memberships.html',
  styleUrl: './recent-memberships.css'
})
export class RecentMemberships implements OnInit {
  private service = inject(ReceptionistService);

  protected readonly pageSize = 10;
  protected readonly page = signal(1);
  protected readonly memberships = signal<RecentMembership[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');
  protected readonly showSellModal = signal(false);
  protected readonly selectedInitialCustomer = signal<CustomerSearchResult | null>(null);
  protected readonly lastUpdatedAt = signal<Date | null>(null);

  protected readonly searchQuery = signal('');
  protected readonly statusFilter = signal<StatusFilter>('all');

  protected readonly skeletonRows = [1, 2, 3, 4, 5];

  protected readonly statusChips: { key: StatusFilter; label: string }[] = [
    { key: 'all', label: 'All' },
    { key: 'active', label: 'Active' },
    { key: 'frozen', label: 'Frozen' },
    { key: 'scheduled', label: 'Scheduled' },
    { key: 'expired', label: 'Expired' },
    { key: 'cancelled', label: 'Cancelled' }
  ];

  protected readonly pageCounts = computed(() => {
    const items = this.memberships();
    let active = 0;
    let frozen = 0;
    let scheduled = 0;
    let expired = 0;
    let cancelled = 0;
    for (const item of items) {
      if (item.status === 0 && item.isFrozen) frozen++;
      else if (item.status === 0) active++;
      else if (item.status === 3) scheduled++;
      else if (item.status === 1) expired++;
      else if (item.status === 2) cancelled++;
    }
    return { active, frozen, scheduled, expired, cancelled };
  });

  protected readonly filteredMemberships = computed(() => {
    const query = this.searchQuery().trim().toLowerCase();
    const filter = this.statusFilter();

    return this.memberships().filter(item => {
      if (filter !== 'all' && this.itemStatusKey(item) !== filter) {
        return false;
      }
      if (!query) {
        return true;
      }
      const name = item.customerFullName.toLowerCase();
      const phone = item.customerPhone.toLowerCase();
      return name.includes(query) || phone.includes(query);
    });
  });

  protected readonly hasActiveFilters = computed(
    () => this.searchQuery().trim().length > 0 || this.statusFilter() !== 'all'
  );

  protected readonly resultsSummary = computed(() => {
    const total = this.memberships().length;
    const shown = this.filteredMemberships().length;
    if (this.hasActiveFilters()) {
      return `Showing ${shown} of ${total} on this page`;
    }
    return `${total} ${total === 1 ? 'membership' : 'memberships'} on this page`;
  });

  protected readonly lastUpdatedLabel = computed(() => {
    const updated = this.lastUpdatedAt();
    if (!updated) {
      return '';
    }
    const elapsedSeconds = Math.floor((Date.now() - updated.getTime()) / 1000);
    if (elapsedSeconds < 60) {
      return 'Updated just now';
    }
    return `Updated ${TIME_FORMATTER.format(updated)}`;
  });

  ngOnInit() {
    this.loadPage(1);
  }

  protected itemStatusLabel(item: RecentMembership): string {
    if (item.status === 0 && item.isFrozen) {
      return 'Frozen';
    }
    return STATUS_LABELS[item.status] ?? 'Unknown';
  }

  protected itemStatusKey(item: RecentMembership): string {
    if (item.status === 0 && item.isFrozen) {
      return 'frozen';
    }
    return STATUS_KEYS[item.status] ?? 'unknown';
  }

  protected statusLabel(status: number): string {
    return STATUS_LABELS[status] ?? 'Unknown';
  }

  protected statusKey(status: number): string {
    return STATUS_KEYS[status] ?? 'unknown';
  }

  protected formatDate(isoDate: string): string {
    const parsed = parseLocalDate(isoDate);
    return parsed ? DATE_FORMATTER.format(parsed) : isoDate;
  }

  protected daysLeftInfo(item: RecentMembership): { label: string; isWarning: boolean } {
    if (item.status === 0) {
      const days = diffDaysFromToday(item.endDate);
      if (days === null) return { label: '—', isWarning: false };
      if (days < 0) {
        const ago = Math.abs(days);
        return { label: `Ended ${ago} ${ago === 1 ? 'day' : 'days'} ago`, isWarning: true };
      }
      if (days === 0) {
        return { label: 'Ends today', isWarning: true };
      }
      return {
        label: `${days} ${days === 1 ? 'day' : 'days'} left`,
        isWarning: days <= 7
      };
    }

    if (item.status === 3) {
      const days = diffDaysFromToday(item.startDate);
      if (days === null) return { label: '—', isWarning: false };
      if (days <= 0) {
        return { label: 'Starts today', isWarning: false };
      }
      return {
        label: `Starts in ${days} ${days === 1 ? 'day' : 'days'}`,
        isWarning: false
      };
    }

    if (item.status === 1) {
      const days = diffDaysFromToday(item.endDate);
      if (days === null) return { label: '—', isWarning: false };
      const ago = Math.max(0, Math.abs(days));
      if (ago === 0) {
        return { label: 'Ended today', isWarning: false };
      }
      return {
        label: `Ended ${ago} ${ago === 1 ? 'day' : 'days'} ago`,
        isWarning: false
      };
    }

    if (item.status === 2) {
      return { label: 'Cancelled', isWarning: false };
    }

    return { label: '—', isWarning: false };
  }

  protected onSearchInput(event: Event) {
    const value = (event.target as HTMLInputElement).value;
    this.searchQuery.set(value);
  }

  protected setStatusFilter(filter: StatusFilter) {
    this.statusFilter.set(filter);
  }

  protected clearFilters() {
    this.searchQuery.set('');
    this.statusFilter.set('all');
  }

  protected openSellModal() {
    this.selectedInitialCustomer.set(null);
    this.showSellModal.set(true);
  }

  protected sellAgain(item: RecentMembership) {
    this.selectedInitialCustomer.set({
      id: item.customerRecordId,
      fullName: item.customerFullName,
      phone: item.customerPhone,
      email: null,
      hasAccount: false
    });
    this.showSellModal.set(true);
  }

  protected closeSellModal() {
    this.showSellModal.set(false);
    this.selectedInitialCustomer.set(null);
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
        this.lastUpdatedAt.set(new Date());
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set("We couldn't load recent memberships. Please try again.");
        this.isLoading.set(false);
      }
    });
  }
}
