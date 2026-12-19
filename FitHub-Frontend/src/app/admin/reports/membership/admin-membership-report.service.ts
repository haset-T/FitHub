import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface MembershipPeriodDto {
  period: string;
  label: string;
  count: number;
  revenue: number;
}

export interface MembershipPackageDto {
  packageName: string;
  count: number;
  revenue: number;
}

export interface MembershipChannelDto {
  channel: string;
  count: number;
  revenue: number;
}

export interface ExpiringMembershipDto {
  customerName: string;
  packageName: string;
  endDate: string;
  daysLeft: number;
}

export interface MembershipReportDto {
  fromDate: string;
  toDate: string;
  todayEthiopia: string;
  groupBy: 'day' | 'month';
  newSold: number;
  soldWithDiscount: number;
  totalRevenue: number;
  activeNow: number;
  scheduledCount: number;
  expiringIn7Days: number;
  expiringSoonTotalCount: number;
  byPeriod: MembershipPeriodDto[];
  byPackage: MembershipPackageDto[];
  byChannel: MembershipChannelDto[];
  expiringSoon: ExpiringMembershipDto[];
}

@Injectable({ providedIn: 'root' })
export class AdminMembershipReportService {
  private http = inject(HttpClient);

  getMembershipReport(fromDate?: string, toDate?: string): Observable<MembershipReportDto> {
    let params = new HttpParams();
    if (fromDate && toDate) {
      params = params.set('fromDate', fromDate).set('toDate', toDate);
    }
    return this.http.get<MembershipReportDto>('/api/reports/membership', { params });
  }

  exportMembershipCsv(fromDate?: string, toDate?: string): Observable<Blob> {
    let params = new HttpParams();
    if (fromDate && toDate) {
      params = params.set('fromDate', fromDate).set('toDate', toDate);
    }
    return this.http.get('/api/reports/membership/export', {
      params,
      responseType: 'blob'
    });
  }
}
