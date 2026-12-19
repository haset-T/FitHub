import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface DiscountPeriodDto {
  period: string;
  label: string;
  items: number;
  discountGiven: number;
}

export interface DiscountOfferBreakdownDto {
  offerId: number | null;
  offerName: string;
  items: number;
  discountGiven: number;
  revenue: number;
}

export interface DiscountItemTypeDto {
  itemType: string;
  items: number;
  discountGiven: number;
}

export interface DiscountChannelDto {
  channel: string;
  items: number;
  discountGiven: number;
}

export interface DiscountOfferListItemDto {
  id: number;
  name: string;
  packageName: string;
  discountPercent: number;
  startDate: string;
  endDate: string;
  status: 'Upcoming' | 'Running' | 'Ended' | string;
  itemsInRange: number;
  discountGivenInRange: number;
}

export interface DiscountReportDto {
  fromDate: string;
  toDate: string;
  todayEthiopia: string;
  groupBy: 'day' | 'month';
  discountedItems: number;
  paymentsWithDiscount: number;
  totalDiscountGiven: number;
  revenueFromDiscounted: number;
  averageDiscountPercent: number;
  discountShareOfRevenue: number;
  runningOffers: number;
  upcomingOffers: number;
  offersTotalCount: number;
  byPeriod: DiscountPeriodDto[];
  byOffer: DiscountOfferBreakdownDto[];
  byItemType: DiscountItemTypeDto[];
  byChannel: DiscountChannelDto[];
  offersList: DiscountOfferListItemDto[];
}

@Injectable({ providedIn: 'root' })
export class AdminDiscountReportService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/reports/discounts';

  getDiscountReport(fromDate?: string, toDate?: string): Observable<DiscountReportDto> {
    const params = this.buildParams(fromDate, toDate);
    return this.http.get<DiscountReportDto>(this.baseUrl, { params });
  }

  exportDiscountCsv(fromDate?: string, toDate?: string): Observable<Blob> {
    const params = this.buildParams(fromDate, toDate);
    return this.http.get(`${this.baseUrl}/export`, {
      params,
      responseType: 'blob'
    });
  }

  private buildParams(fromDate?: string, toDate?: string): HttpParams {
    let params = new HttpParams();
    if (fromDate) {
      params = params.set('fromDate', fromDate);
    }
    if (toDate) {
      params = params.set('toDate', toDate);
    }
    return params;
  }
}
