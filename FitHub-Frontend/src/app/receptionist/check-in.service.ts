import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AuthService } from '../auth/auth.service';


export interface CheckInFreezePreview {
  freezeId: number;
  freezeStartDate: string;
  freezeEndDate: string;
  plannedDays: number;
  actualDaysFrozen: number;
  minFreezeDays: number;
  startedToday: boolean;
  isEarlyEnd: boolean;
  daysChargedToBalance: number;
  daysExtended: number;
  currentMembershipEndDate: string;
  newMembershipEndDate: string;
}

export type CheckInLookupStatus =
  | 'Eligible'
  | 'AlreadyCheckedIn'
  | 'Frozen'
  | 'Expired'
  | 'NotStarted'
  | 'NoAccess';

export interface CheckInLookupItem {
  customerRecordId: number;
  fullName: string;
  phone: string;
  status: CheckInLookupStatus;
  reason: string;
  sourceType: string | null;
  packageName: string | null;
  startDate: string | null;
  endDate: string | null;
  daysLeft: number | null;
  trainerName: string | null;
  hasActiveTrainer: boolean;
  existingCheckInId: number | null;
  existingCheckInAtUtc: string | null;
  freezePreview: CheckInFreezePreview | null;
}

export interface CheckInLookupResponse {
  today: string;
  items: CheckInLookupItem[];
}

export interface CheckInItem {
  id: number;
  customerRecordId: number;
  fullName: string;
  phone: string;
  checkInDate: string;
  checkedInAtUtc: string;
  sourceType: string;
  packageName: string | null;
  method: string;
  isTrainingSession: boolean;
  trainerName: string | null;
  checkedInByUserId: string;
  checkedInByName: string;
  canUndo: boolean;
}

export interface CheckInTodayResponse {
  today: string;
  totalCount: number;
  items: CheckInItem[];
}

export interface CheckInTodayCount {
  today: string;
  count: number;
}

export interface CreateCheckInResponse {
  checkIn: CheckInItem;
  todayCount: number;
  freezeEnded: boolean;
  freezeSummary: CheckInFreezePreview | null;
}

@Injectable({ providedIn: 'root' })
export class CheckInService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private baseUrl = '/api/reception/check-ins';

  lookup(search: string, limit = 10): Observable<CheckInLookupResponse> {
    const params = new HttpParams().set('search', search).set('limit', limit);
    return this.http.get<CheckInLookupResponse>(`${this.baseUrl}/lookup`, { params });
  }

  getToday(date?: string): Observable<CheckInTodayResponse> {
    const params = date ? new HttpParams().set('date', date) : undefined;
    return this.http.get<CheckInTodayResponse>(`${this.baseUrl}/today`, { params });
  }

  getTodayCount(): Observable<CheckInTodayCount> {
    return this.http.get<CheckInTodayCount>(`${this.baseUrl}/today/count`);
  }

  create(
    customerRecordId: number,
    endFreezeConfirmed = false,
    method: 'Manual' | 'FaceId' = 'Manual'
  ): Observable<CreateCheckInResponse> {
    return this.auth.withCsrf(
      this.http.post<CreateCheckInResponse>(this.baseUrl, {
        customerRecordId,
        method: method === 'FaceId' ? 1 : 0,
        endFreezeConfirmed
      })
    );
  }

  undo(id: number, reason?: string): Observable<CheckInTodayCount> {
    return this.auth.withCsrf(
      this.http.post<CheckInTodayCount>(`${this.baseUrl}/${id}/undo`, {
        reason: reason?.trim() || null
      })
    );
  }
}
