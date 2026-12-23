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

export interface ExpiringMembershipItem {
  customerRecordId: number;
  customerName: string;
  packageName: string;
  phone: string;
  endDate: string;
  daysLeft: number;
}

export interface ReceptionDashboard {
  newMembershipsToday: number;
  moneyReceivedToday: number;
  expiringIn7Days: number;
  expiringSoon: ExpiringMembershipItem[];
}

export interface CustomerSearchResult {
  id: number;
  fullName: string;
  phone: string;
  email: string | null;
  hasAccount: boolean;
  currentTrainerId?: number | null;
  currentTrainerName?: string | null;
  currentTrainerIsActive?: boolean | null;
}

export const SHORT_PHONE_HINT =
  'Type at least 4 digits of the phone number, or type a name.';

export type CustomerSearchQuery =
  | { kind: 'empty' }
  | { kind: 'short-phone'; hint: string }
  | { kind: 'phone'; value: string }
  | { kind: 'name'; value: string };

export function classifyCustomerSearch(raw: string): CustomerSearchQuery {
  const trimmed = raw.trim();
  if (!trimmed) {
    return { kind: 'empty' };
  }

  const isPhone = /^[\d\s+\-()]+$/.test(trimmed);
  if (isPhone) {
    const cleaned = trimmed.replace(/[\s\-()]/g, '');
    let digits = cleaned;
    if (cleaned.startsWith('+251')) {
      digits = cleaned.slice(4);
    } else if (cleaned.startsWith('251')) {
      digits = cleaned.slice(3);
    } else if (cleaned.startsWith('0')) {
      digits = cleaned.slice(1);
    }

    if (digits.length < 4 || !/^\d+$/.test(digits)) {
      return { kind: 'short-phone', hint: SHORT_PHONE_HINT };
    }

    return { kind: 'phone', value: trimmed };
  }

  return { kind: 'name', value: trimmed };
}

export type PaymentMethod = 0 | 1;
export type CustomerMembershipStatus = 0 | 1 | 2 | 3;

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
  status: CustomerMembershipStatus | string;
  amountPaid: number;
  paymentMethod: PaymentMethod;
  originalPrice?: number | null;
  discountPercentage?: number | null;
  finalPrice?: number | null;
  discountOfferName?: string | null;
  discountMessage?: string | null;
}

export interface MembershipQuote {
  regularPrice: number;
  originalPrice: number | null;
  discountPercentage: number | null;
  finalPrice: number | null;
  discountOfferName: string | null;
  discountMessage: string | null;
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

  searchCustomers(query: string) {
    const trimmed = query.trim();
    const isPhone = /^[\d\s+\-()]+$/.test(trimmed);
    const params = isPhone
      ? new HttpParams().set('phone', trimmed)
      : new HttpParams().set('name', trimmed);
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

  getQuote(customerRecordId: number, membershipPackageId: number, startDate: string | null) {
    let params = new HttpParams()
      .set('customerRecordId', customerRecordId)
      .set('membershipPackageId', membershipPackageId);
    if (startDate) {
      params = params.set('startDate', startDate);
    }
    return this.http.get<MembershipQuote>('/api/customer-memberships/quote', {
      params,
      headers: { 'Cache-Control': 'no-store' }
    });
  }
}
