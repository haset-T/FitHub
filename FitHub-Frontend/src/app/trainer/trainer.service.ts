import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { AuthService } from '../auth/auth.service';

export interface TrainerShiftDto {
  id: number;
  dayOfWeek: string;
  startTime: string;
  endTime: string;
}

export interface TrainerPortalProfileDto {
  id: number;
  fullName: string;
  email: string;
  phoneNumber: string | null;
  specialty: string;
  yearsOfExperience: number;
  bio: string;
  photoUrl: string | null;
  isActive: boolean;
  shifts: TrainerShiftDto[];
}

export interface TrainerCheckedInTodayDto {
  customerRecordId: number;
  fullName: string;
  checkedInAtUtc: string;
}

export interface TrainerRadarSummaryDto {
  frozenCount: number;
  needsAttentionCount: number;
  endingSoonCount: number;
  onTrackCount: number;
}

export interface TrainerDashboardDto {
  assignedClientCount: number;
  checkedInTodayCount: number;
  checkedInToday: TrainerCheckedInTodayDto[];
  radarSummary: TrainerRadarSummaryDto;
}

export interface TrainerClientSummaryDto {
  customerRecordId: number;
  fullName: string;
  phone: string;
  membershipStatus: string;
  membershipEndDate: string | null;
  daysLeft: number | null;
  radarStatus: string;
  endingSoon: boolean;
  frozenReturnDate: string | null;
  lastCheckInDate: string | null;
  daysSinceLastCheckIn: number | null;
  contacted: boolean;
  lastFollowUpAtUtc: string | null;
  lastFollowUpNote: string | null;
}

export interface TrainerClientCheckInDto {
  id: number;
  checkInDate: string;
  checkedInAtUtc: string;
  sourceType: string;
  method: string;
  isTrainingSession: boolean;
}

export interface TrainerFollowUpDto {
  id: number;
  note: string;
  followedUpAtUtc: string;
}

export interface TrainerClientDetailDto {
  client: TrainerClientSummaryDto;
  assignedStartDate: string;
  assignmentNote: string | null;
  checkInHistory: TrainerClientCheckInDto[];
  followUps: TrainerFollowUpDto[];
}

export interface TrainerRadarResponseDto {
  summary: TrainerRadarSummaryDto;
  frozen: TrainerClientSummaryDto[];
  needsAttention: TrainerClientSummaryDto[];
  endingSoon: TrainerClientSummaryDto[];
  onTrack: TrainerClientSummaryDto[];
}

export interface ChangePasswordPayload {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

@Injectable({ providedIn: 'root' })
export class TrainerService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  getProfile() {
    return this.http.get<TrainerPortalProfileDto>('/api/trainer/profile');
  }

  getDashboard() {
    return this.http.get<TrainerDashboardDto>('/api/trainer/dashboard');
  }

  getClients(search?: string) {
    let params = new HttpParams();
    if (search && search.trim()) {
      params = params.set('search', search.trim());
    }
    return this.http.get<TrainerClientSummaryDto[]>('/api/trainer/clients', { params });
  }

  getRadar() {
    return this.http.get<TrainerRadarResponseDto>('/api/trainer/radar');
  }

  getClientDetail(customerRecordId: number) {
    return this.http.get<TrainerClientDetailDto>(`/api/trainer/clients/${customerRecordId}`);
  }

  createFollowUp(customerRecordId: number, note: string) {
    const request = this.http.post<TrainerFollowUpDto>(
      `/api/trainer/clients/${customerRecordId}/follow-ups`,
      { note }
    );
    return this.auth.withCsrf(request);
  }

  changePassword(payload: ChangePasswordPayload) {
    const request = this.http.post<{ message: string }>('/api/account/password', payload);
    return this.auth.withCsrf(request);
  }
}
