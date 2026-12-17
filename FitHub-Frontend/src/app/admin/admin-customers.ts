import { DecimalPipe } from '@angular/common';
import { Component, HostListener, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Subscription } from 'rxjs';

import {
  AdminCustomerDetailsDto,
  AdminCustomerListItemDto,
  AdminCustomersService,
  CustomerMembershipStatusFilter
} from './admin-customers.service';

const MONTH_SHORT = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'
];

@Component({
  selector: 'app-admin-customers',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './admin-customers.html',
  styleUrl: './admin-customers.css'
})
export class AdminCustomers implements OnInit, OnDestroy {
  private service = inject(AdminCustomersService);

  private searchTimer: ReturnType<typeof setTimeout> | null = null;
  private listSub: Subscription | null = null;
  private detailsSub: Subscription | null = null;

  protected readonly pageSize = 20;

  // Filters & paging
  protected readonly search = signal('');
  protected readonly statusFilter = signal<CustomerMembershipStatusFilter>('all');
  protected readonly page = signal(1);
  protected readonly totalCount = signal(0);

  // List state
  protected readonly items = signal<AdminCustomerListItemDto[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly listError = signal('');

  // Details panel state
  protected readonly selectedCustomerId = signal<number | null>(null);
  protected readonly details = signal<AdminCustomerDetailsDto | null>(null);
  protected readonly detailsLoading = signal(false);
  protected readonly detailsError = signal('');

  protected readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalCount() / this.pageSize))
  );

  ngOnInit() {
    this.loadCustomers();
  }

  ngOnDestroy() {
    if (this.searchTimer !== null) {
      clearTimeout(this.searchTimer);
    }
    this.listSub?.unsubscribe();
    this.detailsSub?.unsubscribe();
  }

  @HostListener('document:keydown.escape')
  onEscapeKey() {
    if (this.selectedCustomerId() !== null) {
      this.closeDetails();
    }
  }

  protected onSearchChange(value: string) {
    this.search.set(value);
    if (this.searchTimer !== null) {
      clearTimeout(this.searchTimer);
    }
    this.searchTimer = setTimeout(() => {
      this.page.set(1);
      this.loadCustomers();
    }, 300);
  }

  protected onStatusChange(value: CustomerMembershipStatusFilter) {
    this.statusFilter.set(value);
    this.page.set(1);
    this.loadCustomers();
  }

  protected goToPage(nextPage: number) {
    if (nextPage < 1 || nextPage > this.totalPages() || nextPage === this.page()) {
      return;
    }
    this.page.set(nextPage);
    this.loadCustomers();
  }

  protected loadCustomers() {
    this.listSub?.unsubscribe();
    this.isLoading.set(true);
    this.listError.set('');

    this.listSub = this.service
      .getCustomers(this.search(), this.statusFilter(), this.page(), this.pageSize)
      .subscribe({
        next: res => {
          this.items.set(res.items);
          this.totalCount.set(res.totalCount);
          this.page.set(res.page);
          this.isLoading.set(false);
        },
        error: err => {
          this.listError.set(
            this.service.extractErrorMessage(err, "We couldn't load customers. Please try again.")
          );
          this.isLoading.set(false);
        }
      });
  }

  protected selectCustomer(customer: AdminCustomerListItemDto) {
    this.selectedCustomerId.set(customer.customerId);
    this.loadDetails(customer.customerId);
  }

  protected retryDetails() {
    const id = this.selectedCustomerId();
    if (id !== null) {
      this.loadDetails(id);
    }
  }

  private loadDetails(customerId: number) {
    this.detailsSub?.unsubscribe();
    this.details.set(null);
    this.detailsLoading.set(true);
    this.detailsError.set('');

    this.detailsSub = this.service.getCustomerDetails(customerId).subscribe({
      next: res => {
        this.details.set(res);
        this.detailsLoading.set(false);
      },
      error: err => {
        this.detailsError.set(
          this.service.extractErrorMessage(err, "We couldn't load customer details. Please try again.")
        );
        this.detailsLoading.set(false);
      }
    });
  }

  protected closeDetails() {
    this.detailsSub?.unsubscribe();
    this.selectedCustomerId.set(null);
    this.details.set(null);
    this.detailsError.set('');
    this.detailsLoading.set(false);
  }

  protected formatPlainDate(dateStr: string | null): string {
    if (!dateStr) {
      return '—';
    }
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateStr.trim());
    if (!match) {
      return dateStr;
    }
    const year = Number(match[1]);
    const monthIndex = Number(match[2]) - 1;
    const day = Number(match[3]);
    const month = MONTH_SHORT[monthIndex] ?? '';
    return `${day} ${month} ${year}`;
  }

  protected formatUtcDateTime(utcString: string | null): string {
    if (!utcString) {
      return '—';
    }
    const trimmed = utcString.trim();
    const hasOffset = /(?:Z|[+-]\d{2}:?\d{2})$/i.test(trimmed);
    const normalized = hasOffset ? trimmed : `${trimmed}Z`;
    const date = new Date(normalized);
    if (Number.isNaN(date.getTime())) {
      return utcString;
    }

    const parts = new Intl.DateTimeFormat('en-GB', {
      timeZone: 'Africa/Addis_Ababa',
      day: 'numeric',
      month: 'short',
      year: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
      hour12: false
    }).formatToParts(date);

    const get = (type: string) => parts.find(p => p.type === type)?.value ?? '';
    return `${get('day')} ${get('month')} ${get('year')}, ${get('hour')}:${get('minute')}`;
  }

  protected formatDaysLeft(daysLeft: number | null): string {
    if (daysLeft === null || daysLeft === undefined) {
      return '';
    }
    if (daysLeft < 0) {
      return 'Ended';
    }
    if (daysLeft === 0) {
      return 'Ends today';
    }
    if (daysLeft === 1) {
      return '1 day left';
    }
    return `${daysLeft} days left`;
  }

  protected formatMembershipStatus(status: string): string {
    switch (status) {
      case 'active':
        return 'Active';
      case 'scheduled':
        return 'Scheduled';
      case 'ended':
        return 'Ended';
      case 'none':
        return 'None';
      default:
        return status;
    }
  }

  protected formatPaymentStatus(status: string): string {
    switch (status) {
      case 'Paid':
        return 'Paid';
      case 'Pending':
        return 'Pending';
      case 'Failed':
        return 'Failed';
      case 'PaidNeedsReview':
        return 'Needs review';
      default:
        return status;
    }
  }

  protected formatPaymentMethod(method: string): string {
    switch (method) {
      case 'BankTransfer':
        return 'Bank transfer';
      case 'Cash':
        return 'Cash';
      case 'Chapa':
        return 'Chapa';
      default:
        return method;
    }
  }

  protected orDash(value: string | null | undefined): string {
    return value && value.trim() ? value : '—';
  }
}
