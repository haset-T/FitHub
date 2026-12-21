import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export type FollowUpTab = 'expiringSoon' | 'recentlyExpired';

export interface FollowUpItem {
  customerRecordId: number;
  fullName: string;
  phone: string;
  email: string | null;
  hasAccount: boolean;
  packageName: string;
  endDate: string;
  daysLeftOrAgo: number;
  status: string;
}

export interface FollowUpSummary {
  expiringSoonCount: number;
  recentlyExpiredCount: number;
  expiringSoonDays: number;
  expiredDays: number;
  today: string;
}

export interface FollowUpListPage {
  items: FollowUpItem[];
  totalCount: number;
  page: number;
  pageSize: number;
  tab: FollowUpTab;
  expiringSoonDays: number;
  expiredDays: number;
  expiringSoonCount: number;
  recentlyExpiredCount: number;
  today: string;
}

@Injectable({ providedIn: 'root' })
export class FollowUpsService {
  private http = inject(HttpClient);

  getSummary() {
    return this.http.get<FollowUpSummary>('/api/reception/follow-ups/summary');
  }

  getPaged(tab: FollowUpTab, search: string, page: number, pageSize: number) {
    let params = new HttpParams()
      .set('tab', tab)
      .set('page', page)
      .set('pageSize', pageSize);
    const trimmed = search.trim();
    if (trimmed) {
      params = params.set('search', trimmed);
    }
    return this.http.get<FollowUpListPage>('/api/reception/follow-ups', { params });
  }
}
