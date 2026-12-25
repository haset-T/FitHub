import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';

import { FreezeMembershipInfo } from '../receptionist/membership-freeze.service';

export interface MyMembership {
  id: number;
  packageName: string;
  startDate: string;
  endDate: string;
  status: string;
  daysLeft: number | null;
  daysUntilStart: number | null;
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

@Injectable({ providedIn: 'root' })
export class CustomerDataService {
  private readonly http = inject(HttpClient);

  getMyMemberships(): Observable<MyMembership[]> {
    return this.http.get<MyMembership[]>('/api/customers/me/memberships');
  }

  getMyFreeze(): Observable<FreezeMembershipInfo | null> {
    return this.http
      .get<FreezeMembershipInfo>('/api/my/membership/freeze', { observe: 'response' })
      .pipe(map(res => (res.status === 204 ? null : res.body)));
  }

  getMyCheckIns(limit = 100): Observable<MyCheckInsResponse> {
    return this.http.get<MyCheckInsResponse>(`/api/customers/me/check-ins?limit=${limit}`);
  }

  getMyTrainer(): Observable<MyTrainer | null> {
    return this.http
      .get<MyTrainer>('/api/customers/me/trainer', { observe: 'response' })
      .pipe(map(res => (res.status === 204 ? null : res.body)));
  }
}
