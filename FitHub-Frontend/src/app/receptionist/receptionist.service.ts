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

export interface CustomerSearchResult {
  id: number;
  fullName: string;
  phone: string;
  email: string | null;
  hasAccount: boolean;
}

export type PaymentMethod = 0 | 1;

export interface AssignMembershipRequest {
  customerRecordId: number;
  membershipPackageId: number;
  startDate: string | null;
  paymentMethod: PaymentMethod;
}

export interface CustomerMembershipResponse {
  id: number;
  customerRecordId: number;
  membershipPackageId: number;
  startDate: string;
  endDate: string;
  status: string;
  amountPaid: number;
  paymentMethod: PaymentMethod;
}

@Injectable({ providedIn: 'root' })
export class ReceptionistService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  getDashboard() {
    return this.http.get<ReceptionDashboard>('/api/reception/dashboard');
  }

  searchCustomersByPhone(phone: string) {
    const params = new HttpParams().set('phone', phone);
    return this.http.get<CustomerSearchResult[]>('/api/customer-records/search', { params });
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

  assignMembership(request: AssignMembershipRequest) {
    return this.auth.withCsrf(
      this.http.post<CustomerMembershipResponse>('/api/customer-memberships', request)
    );
  }
}
