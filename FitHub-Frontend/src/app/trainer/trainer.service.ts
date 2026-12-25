import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { tap } from 'rxjs';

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
  fitnessPhotoUrl?: string | null;
  pendingPhotoStatus?: string | null;
  pendingFitnessPhotoStatus?: string | null;
  hasPendingPhoto?: boolean;
  hasPendingFitnessPhoto?: boolean;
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
  upcomingClientCount: number;
  checkedInTodayCount: number;
  checkedInToday: TrainerCheckedInTodayDto[];
  radarSummary: TrainerRadarSummaryDto;
}

export interface TrainerNotificationDto {
  id: number;
  type: string;
  title: string;
  message: string;
  customerRecordId: number | null;
  canOpenClient: boolean;
  isRead: boolean;
  createdAtUtc: string;
  readAtUtc: string | null;
}

export interface TrainerNotificationUnreadCountDto {
  count: number;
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
  trainerPeriodEndDate?: string | null;
  trainerDaysLeft?: number | null;
  frozenStartDate?: string | null;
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

  readonly unreadNotificationCount = signal(0);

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

  getUnreadNotificationCount() {
    return this.http
      .get<TrainerNotificationUnreadCountDto>('/api/trainer/notifications/unread-count')
      .pipe(tap(res => this.unreadNotificationCount.set(res.count)));
  }

  refreshUnreadNotificationCount() {
    this.getUnreadNotificationCount().subscribe({
      error: () => {
        // Keep last known count on transient failure.
      }
    });
  }

  getNotifications() {
    return this.http.get<TrainerNotificationDto[]>('/api/trainer/notifications');
  }

  markNotificationRead(id: number) {
    const request = this.http.post<void>(`/api/trainer/notifications/${id}/read`, {});
    return this.auth.withCsrf(request).pipe(
      tap(() => {
        this.unreadNotificationCount.update(c => Math.max(0, c - 1));
      })
    );
  }

  markAllNotificationsRead() {
    const request = this.http.post<void>('/api/trainer/notifications/read-all', {});
    return this.auth.withCsrf(request).pipe(
      tap(() => {
        this.unreadNotificationCount.set(0);
      })
    );
  }

  uploadProfilePhoto(kind: 'profile' | 'fitness', file: File) {
    const formData = new FormData();
    formData.append('file', file);
    const request = this.http.post<{ kind: string; status: string }>(
      `/api/trainer/profile/photo?kind=${kind}`,
      formData
    );
    return this.auth.withCsrf(request);
  }

  removeProfilePhoto(kind: 'profile' | 'fitness') {
    const request = this.http.delete<{ kind: string; cancelledPendingOnly: boolean }>(
      `/api/trainer/profile/photo?kind=${kind}`
    );
    return this.auth.withCsrf(request);
  }
}
