import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { AuthService } from '../auth/auth.service';

import { RecentMembership } from './recent-membership';

export interface CreateCustomerRecordRequest {
  fullName: string;
  phone: string;
  email: string | null;
}

export interface CustomerRecord {
  id: number;
  fullName: string;
  phone: string;
  email: string | null;
  createdAtUtc: string;
}

export interface ReceptionDashboard {
  newMembershipsToday: number;
  moneyReceivedToday: number;
  expiringIn7Days: number;
}

@Injectable({ providedIn: 'root' })
export class ReceptionistService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  getDashboard() {
    return this.http.get<ReceptionDashboard>('/api/reception/dashboard');
  }

  getRecent(page: number, pageSize: number) {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<RecentMembership[]>('/api/customer-memberships/recent', { params });
  }

  registerWalkIn(request: CreateCustomerRecordRequest) {
    return this.auth.withCsrf(
      this.http.post<CustomerRecord>('/api/customer-records', request)
    );
  }
}
