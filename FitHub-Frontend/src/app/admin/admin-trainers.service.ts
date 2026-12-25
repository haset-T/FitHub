import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { forkJoin } from 'rxjs';

import { AuthService } from '../auth/auth.service';

export type TrainerGender = 'Male' | 'Female';

export type DayOfWeekName =
  | 'Monday'
  | 'Tuesday'
  | 'Wednesday'
  | 'Thursday'
  | 'Friday'
  | 'Saturday'
  | 'Sunday';

export interface TrainerShiftDto {
  id: number;
  dayOfWeek: DayOfWeekName;
  startTime: string;
  endTime: string;
}

export interface TrainerShiftInput {
  dayOfWeek: DayOfWeekName;
  startTime: string;
  endTime: string;
}

export interface AdminTrainerDto {
  id: number;
  userId: string;
  fullName: string;
  gender: TrainerGender;
  yearsOfExperience: number;
  certification: string;
  bio: string;
  photoUrl: string | null;
  fitnessPhotoUrl?: string | null;
  hasPendingPhoto?: boolean;
  hasPendingFitnessPhoto?: boolean;
  isActive: boolean;
  staffAccountActive: boolean;
  shifts: TrainerShiftDto[];
}

export interface CreateStaffRequest {
  userName: string;
  fullName: string;
  phone: string;
  temporaryPassword: string;
  role: 'Trainer';
}

export interface StaffDto {
  id: string;
  userName: string;
  fullName: string;
  phone: string;
  role: string;
  isActive: boolean;
  mustChangePassword: boolean;
}

export interface CreateTrainerProfileRequest {
  userId: string;
  gender: TrainerGender;
  yearsOfExperience: number;
  certification: string;
  bio: string;
  photoUrl: string | null;
}

export interface UpdateTrainerProfileRequest {
  gender: TrainerGender;
  yearsOfExperience: number;
  certification: string;
  bio: string;
  photoUrl: string | null;
}

export interface TrainerFeeDto {
  price: number;
}

@Injectable({ providedIn: 'root' })
export class AdminTrainersService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  listTrainers() {
    return this.http.get<AdminTrainerDto[]>('/api/trainers/admin');
  }

  createTrainerStaff(request: CreateStaffRequest) {
    return this.auth.withCsrf(this.http.post<StaffDto>('/api/staff', request));
  }

  createTrainerProfile(request: CreateTrainerProfileRequest) {
    return this.auth.withCsrf(this.http.post<AdminTrainerDto>('/api/trainers', request));
  }

  updateTrainerProfile(id: number, request: UpdateTrainerProfileRequest) {
    return this.auth.withCsrf(this.http.put<AdminTrainerDto>(`/api/trainers/${id}`, request));
  }

  setShifts(id: number, shifts: TrainerShiftInput[]) {
    return this.auth.withCsrf(
      this.http.put<TrainerShiftDto[]>(`/api/trainers/${id}/shifts`, { shifts })
    );
  }

  deactivateTrainer(trainerId: number, userId: string) {
    return this.auth.withCsrf(
      forkJoin([
        this.http.post<void>(`/api/trainers/${trainerId}/deactivate`, {}),
        this.http.post<void>(`/api/staff/${userId}/deactivate`, {})
      ])
    );
  }

  approvePhoto(trainerId: number, kind: 'profile' | 'fitness') {
    return this.auth.withCsrf(
      this.http.post<{ kind: string; url: string }>(
        `/api/trainers/${trainerId}/photo/${kind}/approve`,
        {}
      )
    );
  }

  rejectPhoto(trainerId: number, kind: 'profile' | 'fitness') {
    return this.auth.withCsrf(
      this.http.post<{ kind: string; status: string }>(
        `/api/trainers/${trainerId}/photo/${kind}/reject`,
        {}
      )
    );
  }

  reactivateTrainer(trainerId: number, userId: string) {
    return this.auth.withCsrf(
      forkJoin([
        this.http.post<void>(`/api/trainers/${trainerId}/reactivate`, {}),
        this.http.post<void>(`/api/staff/${userId}/activate`, {})
      ])
    );
  }

  getFee() {
    return this.http.get<TrainerFeeDto>('/api/trainers/fee');
  }

  setFee(price: number) {
    return this.auth.withCsrf(this.http.put<TrainerFeeDto>('/api/trainers/fee', { price }));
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
        if (typeof body.title === 'string' && body.title.trim()) {
          return body.title;
        }
      }
      if (typeof body === 'string' && body.trim()) {
        return body;
      }
    }
    return fallback;
  }
}
