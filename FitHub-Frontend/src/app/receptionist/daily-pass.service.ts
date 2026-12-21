import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '../auth/auth.service';
import { PaymentMethod } from './receptionist.service';

export interface DailyPassConfig {
  unitPrice: number;
  today: string;
  maxDate: string;
  daysAheadLimit: number;
  maxDatesPerPurchase: number;
  maxDatesPerSale: number;
  windowDays: number;
}

export interface DeskDailyPassQuote {
  unitPrice: number;
  count: number;
  totalAmount: number;
  dates: string[];
}

export interface SellDailyPassRequest {
  customerRecordId: number;
  dates: string[];
  paymentMethod: PaymentMethod;
}

export interface SellDailyPassResponse {
  paymentId: number;
  customerRecordId: number;
  customerName: string;
  customerPhone: string;
  unitPrice: number;
  dates: string[];
  totalAmount: number;
  paymentMethod: string;
  soldAtUtc: string;
}

export interface CustomerDailyPassDates {
  customerRecordId: number;
  dates: string[];
}

export interface DeskDailyPassListItem {
  id: number;
  paymentId: number;
  customerRecordId: number;
  customerName: string;
  customerPhone: string;
  passDate: string;
  status: string;
  paymentMethod: string;
  unitPrice: number;
  createdAtUtc: string;
}

export interface DeskDailyPassListPage {
  items: DeskDailyPassListItem[];
  totalCount: number;
  page: number;
  pageSize: number;
  today: string;
}

export interface DeskDailyPassSummary {
  passesToday: number;
  upcomingPasses: number;
  soldTodayCount: number;
  revenueToday: number;
  today: string;
}

export type DailyPassFilter = 'today' | 'upcoming' | 'past';

@Injectable({ providedIn: 'root' })
export class DailyPassService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  getConfig() {
    return this.http.get<DailyPassConfig>('/api/daily-passes/config');
  }

  getQuote(dates: string[]) {
    let params = new HttpParams();
    for (const date of dates) {
      params = params.append('dates', date);
    }
    return this.http.get<DeskDailyPassQuote>('/api/daily-passes/quote', {
      params,
      headers: { 'Cache-Control': 'no-store' }
    });
  }

  getCustomerDates(customerRecordId: number) {
    return this.http.get<CustomerDailyPassDates>(
      `/api/daily-passes/customer/${customerRecordId}/dates`
    );
  }

  getSummary() {
    return this.http.get<DeskDailyPassSummary>('/api/daily-passes/summary');
  }

  getPaged(filter: DailyPassFilter, search: string, page: number, pageSize: number) {
    let params = new HttpParams()
      .set('filter', filter)
      .set('page', page)
      .set('pageSize', pageSize);
    const trimmed = search.trim();
    if (trimmed) {
      params = params.set('search', trimmed);
    }
    return this.http.get<DeskDailyPassListPage>('/api/daily-passes', { params });
  }

  sell(request: SellDailyPassRequest) {
    return this.auth.withCsrf(
      this.http.post<SellDailyPassResponse>('/api/daily-passes', request)
    );
  }
}
