import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export type CustomerMembershipStatusFilter = 'all' | 'active' | 'scheduled' | 'ended' | 'none';
export type CustomerMembershipStatus = 'active' | 'scheduled' | 'ended' | 'none';

export interface AdminCustomerListItemDto {
  customerId: number;
  fullName: string;
  phone: string;
  email: string | null;
  membershipStatus: CustomerMembershipStatus;
  currentMembershipEndDate: string | null;
  daysLeft: number | null;
  firstMembershipAtUtc: string | null;
}

export interface AdminCustomerListResponseDto {
  items: AdminCustomerListItemDto[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface AdminCustomerProfileDto {
  customerId: number;
  fullName: string;
  phone: string;
  email: string | null;
  firstMembershipAtUtc: string | null;
}

export interface AdminCustomerMembershipDto {
  packageName: string;
  startDate: string;
  endDate: string;
  daysLeft: number | null;
  status: 'active' | 'scheduled' | 'ended';
}

export interface AdminCustomerPaymentDto {
  dateUtc: string;
  amount: number;
  status: string;
  method: string;
}

export interface AdminCustomerDetailsDto {
  profile: AdminCustomerProfileDto;
  currentMembership: AdminCustomerMembershipDto | null;
  membershipHistory: AdminCustomerMembershipDto[];
  recentPayments: AdminCustomerPaymentDto[];
}

@Injectable({ providedIn: 'root' })
export class AdminCustomersService {
  private http = inject(HttpClient);

  getCustomers(search: string, status: CustomerMembershipStatusFilter, page: number, pageSize: number) {
    let params = new HttpParams()
      .set('status', status)
      .set('page', String(page))
      .set('pageSize', String(pageSize));

    const trimmed = search.trim();
    if (trimmed) {
      params = params.set('search', trimmed);
    }

    return this.http.get<AdminCustomerListResponseDto>('/api/admin/customers', { params });
  }

  getCustomerDetails(customerId: number) {
    return this.http.get<AdminCustomerDetailsDto>(`/api/admin/customers/${customerId}`);
  }

  extractErrorMessage(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      const body = err.error;
      if (body && typeof body === 'object') {
        if (typeof body.detail === 'string' && body.detail.trim()) {
          return body.detail;
        }
        if (body.errors && typeof body.errors === 'object') {
          const firstKey = Object.keys(body.errors)[0];
          const messages = firstKey ? body.errors[firstKey] : null;
          if (Array.isArray(messages) && typeof messages[0] === 'string') {
            return messages[0];
          }
        }
      }
      if (typeof body === 'string' && body.trim()) {
        return body;
      }
    }
    return fallback;
  }
}
