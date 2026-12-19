import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export interface AdminPaymentListItem {
  id: number;
  customerName: string;
  customerEmail: string | null;
  customerPhone: string | null;
  amountPaid: number;
  currency: string;
  paymentMethod: string;
  status: string;
  dateEthiopia: string;
  txRef: string | null;
}

export interface AdminPaymentsPage {
  items: AdminPaymentListItem[];
  totalCount: number;
  paidTotalAmount: number;
  paidCount: number;
  needsReviewCount: number;
  page: number;
  pageSize: number;
}

export interface AdminPaymentItem {
  name: string;
  itemType: string;
  quantity: number;
  originalUnitPrice: number | null;
  discountPercentage: number | null;
  unitPrice: number;
  lineTotal: number;
  startDate: string | null;
  dailyPassDatesCsv: string | null;
}

export interface AdminPaymentDetail {
  id: number;
  customerName: string;
  customerEmail: string | null;
  customerPhone: string | null;
  amountPaid: number;
  currency: string;
  paymentMethod: string;
  status: string;
  txRef: string | null;
  createdAtEthiopia: string;
  paidAtEthiopia: string | null;
  receivedBy: string | null;
  items: AdminPaymentItem[];
}

export interface AdminPaymentFilters {
  status: string;
  method: string;
  fromDate: string;
  toDate: string;
  search: string;
  page: number;
  pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class AdminPaymentsService {
  private http = inject(HttpClient);

  getPayments(filters: AdminPaymentFilters) {
    let params = new HttpParams()
      .set('page', filters.page)
      .set('pageSize', filters.pageSize);

    if (filters.status && filters.status !== 'all') {
      params = params.set('status', filters.status);
    }
    if (filters.method && filters.method !== 'all') {
      params = params.set('method', filters.method);
    }
    if (filters.fromDate) {
      params = params.set('fromDate', filters.fromDate);
    }
    if (filters.toDate) {
      params = params.set('toDate', filters.toDate);
    }
    if (filters.search.trim()) {
      params = params.set('search', filters.search.trim());
    }

    return this.http.get<AdminPaymentsPage>('/api/payments', {
      params,
      headers: { 'Cache-Control': 'no-store' }
    });
  }

  getDetail(id: number) {
    return this.http.get<AdminPaymentDetail>(`/api/payments/${id}`, {
      headers: { 'Cache-Control': 'no-store' }
    });
  }
}
