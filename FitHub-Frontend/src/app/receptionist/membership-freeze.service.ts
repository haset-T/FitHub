import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AuthService } from '../auth/auth.service';

export interface FreezeHistoryItem {
  id: number;
  startDate: string;
  plannedDays: number;
  endDate: string;
  actualDaysUsed: number | null;
  unfrozenAtUtc: string | null;
  reason: string | null;
  isActive: boolean;
  createdAtUtc: string;
}

export interface ScheduledRenewalPreview {
  id: number;
  packageName: string;
  startDate: string;
  endDate: string;
}

export interface FreezeMembershipInfo {
  id: number;
  customerRecordId: number;
  customerFullName: string;
  customerPhone: string;
  packageName: string;
  startDate: string;
  endDate: string;
  freezeDaysAllowed: number;
  freezeDaysUsed: number;
  freezeDaysRemaining: number;
  isFrozen: boolean;
  minFreezeDays: number;
  maxFreezeCount: number;
  freezesUsedCount: number;
  canFreeze: boolean;
  cannotFreezeReason: string | null;
  activeFreeze: FreezeHistoryItem | null;
  history: FreezeHistoryItem[];
  scheduledRenewals: ScheduledRenewalPreview[];
}

export interface ReceptionFreezeSummary {
  currentlyFrozen: number;
  returningWithin3Days: number;
  startedThisMonth: number;
  upcomingCount: number;
}

export interface FrozenMemberItem {
  membershipId: number;
  customerRecordId: number;
  customerFullName: string;
  customerPhone: string;
  packageName: string;
  freezeStartDate: string;
  freezeEndDate: string;
  plannedDays: number;
  daysRemaining: number;
  membershipEndDate: string;
  reason: string | null;
}

export interface UpcomingFreezeItem {
  freezeId: number;
  membershipId: number;
  customerRecordId: number;
  customerFullName: string;
  customerPhone: string;
  packageName: string;
  freezeStartDate: string;
  freezeEndDate: string;
  plannedDays: number;
  membershipEndDate: string;
  reason: string | null;
}

export interface ReceptionFreezesResponse {
  summary: ReceptionFreezeSummary;
  frozenMembers: FrozenMemberItem[];
  upcomingFreezes: UpcomingFreezeItem[];
}

export interface FreezeMembershipRequest {
  days: number;
  reason: string | null;
  startDate?: string | null;
  endDate?: string | null;
  confirmTrainerNotFrozen?: boolean;
}

@Injectable({ providedIn: 'root' })
export class MembershipFreezeService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  getReceptionFreezes(search?: string, limit = 50): Observable<ReceptionFreezesResponse> {
    let params = new HttpParams().set('limit', String(limit));
    const trimmed = search?.trim();
    if (trimmed) {
      params = params.set('search', trimmed);
    }
    return this.http.get<ReceptionFreezesResponse>('/api/reception/freezes', { params });
  }

  getCustomerFreezeSummary(customerId: number): Observable<FreezeMembershipInfo | null> {
    return this.http.get<FreezeMembershipInfo | null>(
      `/api/reception/customers/${customerId}/freeze-summary`
    );
  }

  freezeMembership(
    membershipId: number,
    request: FreezeMembershipRequest
  ): Observable<FreezeMembershipInfo> {
    return this.auth.withCsrf(
      this.http.post<FreezeMembershipInfo>(
        `/api/reception/memberships/${membershipId}/freeze`,
        request
      )
    );
  }

  unfreezeMembership(membershipId: number): Observable<FreezeMembershipInfo> {
    return this.auth.withCsrf(
      this.http.post<FreezeMembershipInfo>(
        `/api/reception/memberships/${membershipId}/unfreeze`,
        {}
      )
    );
  }

  cancelFreeze(freezeId: number): Observable<FreezeMembershipInfo> {
    return this.auth.withCsrf(
      this.http.post<FreezeMembershipInfo>(
        `/api/reception/freezes/${freezeId}/cancel`,
        {}
      )
    );
  }
}
