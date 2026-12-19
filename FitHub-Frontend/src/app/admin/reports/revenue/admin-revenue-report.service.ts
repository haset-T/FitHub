import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface NeedsReviewSummaryDto {
  count: number;
  amount: number;
}

export interface DiscountSummaryDto {
  amount: number;
  itemCount: number;
}

export interface RevenuePeriodDto {
  period: string;
  label: string;
  revenue: number;
  count: number;
}

export interface RevenueMethodDto {
  method: string;
  revenue: number;
  count: number;
}

export interface RevenueItemTypeDto {
  itemType: string;
  countType: 'lineItems' | 'payments';
  revenue: number;
  count: number;
}

export interface RevenueReportDto {
  fromDate: string;
  toDate: string;
  todayEthiopia: string;
  groupBy: 'day' | 'month';
  totalRevenue: number;
  paidCount: number;
  averagePayment: number;
  needsReview: NeedsReviewSummaryDto;
  discountsGiven: DiscountSummaryDto;
  byPeriod: RevenuePeriodDto[];
  byMethod: RevenueMethodDto[];
  byItemType: RevenueItemTypeDto[];
}

@Injectable({ providedIn: 'root' })
export class AdminRevenueReportService {
  private http = inject(HttpClient);

  getRevenue(fromDate?: string, toDate?: string): Observable<RevenueReportDto> {
    let params = new HttpParams();
    if (fromDate && toDate) {
      params = params.set('fromDate', fromDate).set('toDate', toDate);
    }
    return this.http.get<RevenueReportDto>('/api/reports/revenue', { params });
  }

  exportRevenueCsv(fromDate?: string, toDate?: string): Observable<Blob> {
    let params = new HttpParams();
    if (fromDate && toDate) {
      params = params.set('fromDate', fromDate).set('toDate', toDate);
    }
    return this.http.get('/api/reports/revenue/export', {
      params,
      responseType: 'blob'
    });
  }
}
