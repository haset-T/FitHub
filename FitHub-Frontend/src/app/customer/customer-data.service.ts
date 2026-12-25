import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, map, tap } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import {
  FreezeMembershipInfo,
  FreezeMembershipRequest
} from '../receptionist/membership-freeze.service';

export interface MyMembership {
  id: number;
  packageName: string;
  startDate: string;
  endDate: string;
  status: string;
  daysLeft: number | null;
  daysUntilStart: number | null;
}

export interface MyPayment {
  id: number;
  amountPaid: number;
  currency: string;
  paymentMethod: string;
  status: string;
  packageName: string | null;
  txRef: string | null;
  createdAtUtc: string;
  paidAtUtc: string | null;
}

export interface MyCheckInItem {
  id: number;
  checkInDate: string;
  checkedInAtUtc: string;
  sourceType: string;
  method: string;
  isTrainingSession: boolean;
}

export interface MyCheckInsResponse {
  thisMonthCount: number;
  totalCount: number;
  items: MyCheckInItem[];
}

export interface MyTrainerShift {
  id: number;
  dayOfWeek: number | string;
  startTime: string;
  endTime: string;
}

export interface MyTrainer {
  trainerProfileId: number;
  fullName: string;
  gender: string;
  yearsOfExperience: number;
  certification: string | null;
  bio: string | null;
  photoUrl: string | null;
  startDate: string;
  periodEndDate: string | null;
  shifts: MyTrainerShift[];
}

export interface MyProfile {
  fullName: string;
  phone: string;
  email: string;
  userName: string;
  photoUrl?: string | null;
}

export interface UpdateMyProfileRequest {
  fullName: string;
  phone: string;
}

export interface ChangeMyPasswordRequest {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export interface CustomerMembershipQuote {
  membershipPackageId: number;
  packageName: string;
  durationInMonths: number;
  startDate: string;
  endDate: string;
  originalPrice: number;
  discountPercentage: number | null;
  finalPrice: number;
  discountOfferName: string | null;
  discountMessage: string | null;
  currency: string;
  hasOverlap: boolean;
}

export interface MembershipRequestItem {
  id: number;
  referenceCode: string;
  customerRecordId: number;
  customerFullName: string;
  customerPhone: string;
  membershipPackageId: number;
  packageName: string;
  requestedStartDate: string;
  originalPrice: number;
  discountPercentage: number | null;
  discountOfferName: string | null;
  finalPrice: number;
  currency: string;
  status: string;
  createdAtUtc: string;
  expiresAtUtc: string;
  resolvedAtUtc: string | null;
  rejectionReason: string | null;
}

export interface ReceptionMembershipRequestsResponse {
  pendingCount: number;
  items: MembershipRequestItem[];
}

@Injectable({ providedIn: 'root' })
export class CustomerDataService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  readonly profilePhotoUrl = signal<string | null>(null);
  readonly profileFullName = signal<string | null>(null);

  getMyMemberships(): Observable<MyMembership[]> {
    return this.http.get<MyMembership[]>('/api/customers/me/memberships');
  }

  getMyFreeze(): Observable<FreezeMembershipInfo | null> {
    return this.http
      .get<FreezeMembershipInfo>('/api/my/membership/freeze', { observe: 'response' })
      .pipe(map(res => (res.status === 204 ? null : res.body)));
  }

  freezeMyMembership(request: FreezeMembershipRequest): Observable<FreezeMembershipInfo> {
    return this.auth.withCsrf(
      this.http.post<FreezeMembershipInfo>('/api/my/membership/freeze', request)
    );
  }

  unfreezeMyMembership(): Observable<FreezeMembershipInfo> {
    return this.auth.withCsrf(
      this.http.post<FreezeMembershipInfo>('/api/my/membership/unfreeze', {})
    );
  }

  cancelMyFreeze(freezeId: number): Observable<FreezeMembershipInfo> {
    return this.auth.withCsrf(
      this.http.post<FreezeMembershipInfo>(`/api/my/membership/freezes/${freezeId}/cancel`, {})
    );
  }

  getMyPayments(): Observable<MyPayment[]> {
    return this.http.get<MyPayment[]>('/api/customers/me/payments');
  }

  getMyCheckIns(limit = 200): Observable<MyCheckInsResponse> {
    return this.http.get<MyCheckInsResponse>(`/api/customers/me/check-ins?limit=${limit}`);
  }

  getMyTrainer(): Observable<MyTrainer | null> {
    return this.http
      .get<MyTrainer>('/api/customers/me/trainer', { observe: 'response' })
      .pipe(map(res => (res.status === 204 ? null : res.body)));
  }

  getMyProfile(): Observable<MyProfile> {
    return this.http.get<MyProfile>('/api/customers/me/profile').pipe(
      tap(p => {
        this.profilePhotoUrl.set(p.photoUrl ? `${p.photoUrl}?v=${Date.now()}` : null);
        this.profileFullName.set(p.fullName?.trim() || null);
      })
    );
  }

  updateMyProfile(request: UpdateMyProfileRequest): Observable<MyProfile> {
    return this.auth.withCsrf(this.http.put<MyProfile>('/api/customers/me/profile', request)).pipe(
      tap(p => this.profileFullName.set(p.fullName?.trim() || null))
    );
  }

  uploadMyPhoto(file: File): Observable<{ photoUrl: string }> {
    const form = new FormData();
    form.append('file', file);
    return this.auth.withCsrf(this.http.post<{ photoUrl: string }>('/api/customers/me/photo', form)).pipe(
      tap(res => this.profilePhotoUrl.set(`${res.photoUrl}?v=${Date.now()}`))
    );
  }

  deleteMyPhoto(): Observable<void> {
    return this.auth.withCsrf(this.http.delete<void>('/api/customers/me/photo')).pipe(
      tap(() => this.profilePhotoUrl.set(null))
    );
  }

  changeMyPassword(request: ChangeMyPasswordRequest): Observable<void> {
    return this.auth.withCsrf(this.http.post<void>('/api/customers/me/password', request));
  }

  getMyMembershipQuote(membershipPackageId: number, startDate?: string): Observable<CustomerMembershipQuote> {
    const query = startDate
      ? `?membershipPackageId=${membershipPackageId}&startDate=${encodeURIComponent(startDate)}`
      : `?membershipPackageId=${membershipPackageId}`;
    return this.http.get<CustomerMembershipQuote>(`/api/customers/me/membership-quote${query}`);
  }

  getMyMembershipRequests(): Observable<MembershipRequestItem[]> {
    return this.http.get<MembershipRequestItem[]>('/api/customers/me/membership-requests');
  }

  createMyMembershipRequest(membershipPackageId: number, startDate: string): Observable<MembershipRequestItem> {
    return this.auth.withCsrf(
      this.http.post<MembershipRequestItem>('/api/customers/me/membership-requests', {
        membershipPackageId,
        startDate
      })
    );
  }

  cancelMyMembershipRequest(id: number): Observable<MembershipRequestItem> {
    return this.auth.withCsrf(
      this.http.post<MembershipRequestItem>(`/api/customers/me/membership-requests/${id}/cancel`, {})
    );
  }
}
