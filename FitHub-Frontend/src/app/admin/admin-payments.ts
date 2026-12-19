import { DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import {
  AdminPaymentDetail,
  AdminPaymentListItem,
  AdminPaymentsPage,
  AdminPaymentsService
} from './admin-payments.service';

@Component({
  selector: 'app-admin-payments',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './admin-payments.html',
  styleUrl: './admin-payments.css'
})
export class AdminPayments implements OnInit {
  private service = inject(AdminPaymentsService);

  protected readonly pageData = signal<AdminPaymentsPage | null>(null);
  protected readonly loading = signal(true);
  protected readonly listError = signal<string | null>(null);

  // Filters
  protected readonly statusFilter = signal('all');
  protected readonly methodFilter = signal('all');
  protected readonly fromDate = signal('');
  protected readonly toDate = signal('');
  protected readonly search = signal('');
  protected readonly page = signal(1);
  protected readonly pageSize = 20;

  protected readonly totalPages = computed(() => {
    const total = this.pageData()?.totalCount ?? 0;
    return Math.max(1, Math.ceil(total / this.pageSize));
  });

  // Detail modal
  protected readonly detailOpen = signal(false);
  protected readonly detailLoading = signal(false);
  protected readonly detailError = signal<string | null>(null);
  protected readonly detail = signal<AdminPaymentDetail | null>(null);

  ngOnInit() {
    this.loadPayments();
  }

  @HostListener('document:keydown.escape')
  onEscape() {
    if (this.detailOpen()) {
      this.closeDetail();
    }
  }

  onFilterChange() {
    this.page.set(1);
    this.loadPayments();
  }

  clearFilters() {
    this.statusFilter.set('all');
    this.methodFilter.set('all');
    this.fromDate.set('');
    this.toDate.set('');
    this.search.set('');
    this.page.set(1);
    this.loadPayments();
  }

  goToPage(nextPage: number) {
    if (nextPage < 1 || nextPage > this.totalPages() || nextPage === this.page()) {
      return;
    }
    this.page.set(nextPage);
    this.loadPayments();
  }

  loadPayments() {
    this.loading.set(true);
    this.listError.set(null);

    this.service
      .getPayments({
        status: this.statusFilter(),
        method: this.methodFilter(),
        fromDate: this.fromDate(),
        toDate: this.toDate(),
        search: this.search(),
        page: this.page(),
        pageSize: this.pageSize
      })
      .subscribe({
        next: data => {
          this.pageData.set(data);
          this.loading.set(false);
        },
        error: err => {
          this.listError.set(this.extractError(err, 'Could not load payments.'));
          this.loading.set(false);
        }
      });
  }

  openDetail(item: AdminPaymentListItem) {
    this.detailOpen.set(true);
    this.detailLoading.set(true);
    this.detailError.set(null);
    this.detail.set(null);

    this.service.getDetail(item.id).subscribe({
      next: d => {
        this.detail.set(d);
        this.detailLoading.set(false);
      },
      error: err => {
        this.detailError.set(this.extractError(err, 'Could not load payment details.'));
        this.detailLoading.set(false);
      }
    });
  }

  closeDetail() {
    this.detailOpen.set(false);
    this.detail.set(null);
    this.detailError.set(null);
  }

  formatStatus(status: string): string {
    return status === 'PaidNeedsReview' ? 'Needs review' : status;
  }

  formatMethod(method: string): string {
    return switchMethod(method);
  }

  private extractError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const detail = err.error?.detail;
      if (typeof detail === 'string' && detail.trim()) {
        return detail;
      }
    }
    return fallback;
  }
}

function switchMethod(method: string): string {
  if (method === 'BankTransfer') {
    return 'Bank transfer';
  }
  if (method === 'Chapa') {
    return 'Online (Chapa)';
  }
  return method;
}
