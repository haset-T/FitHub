import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface DailyPassPeriodDto {
  period: string;
  label: string;
  count: number;
  revenue: number;
}

export interface DailyPassChannelDto {
  channel: string;
  count: number;
  revenue: number;
}

export interface DailyPassWeekdayDto {
  weekday: string;
  count: number;
  revenue: number;
}

export interface UpcomingDailyPassDto {
  customerName: string;
  passDate: string;
  channel: string;
  daysFromToday: number;
}

export interface DailyPassReportDto {
  fromDate: string;
  toDate: string;
  todayEthiopia: string;
  groupBy: 'day' | 'month';
  passesSold: number;
  totalRevenue: number;
  soldWithDiscount: number;
  averagePerPass: number;
  validToday: number;
  upcomingPasses: number;
  upcomingPassesTotalCount: number;
  byPeriod: DailyPassPeriodDto[];
  byChannel: DailyPassChannelDto[];
  byWeekday: DailyPassWeekdayDto[];
  upcomingPassesList: UpcomingDailyPassDto[];
}

@Injectable({ providedIn: 'root' })
export class AdminDailyPassReportService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/reports/dailypass';

  getDailyPassReport(fromDate?: string, toDate?: string): Observable<DailyPassReportDto> {
    const params = this.buildParams(fromDate, toDate);
    return this.http.get<DailyPassReportDto>(this.baseUrl, { params });
  }

  exportDailyPassCsv(fromDate?: string, toDate?: string): Observable<Blob> {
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
