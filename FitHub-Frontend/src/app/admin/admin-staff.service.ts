import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { AuthService } from '../auth/auth.service';

export type StaffRoleOption = 'Trainer' | 'Receptionist';

export interface StaffDto {
  id: string;
  userName: string;
  fullName: string;
  phone: string;
  role: string;
  isActive: boolean;
  mustChangePassword: boolean;
}

export interface CreateStaffRequest {
  userName: string;
  fullName: string;
  phone: string;
  temporaryPassword: string;
  role: StaffRoleOption;
}

export interface ResetStaffPasswordResponse {
  id: string;
  userName: string;
  temporaryPassword: string;
}

interface TrainerProfileSummaryDto {
  userId: string;
}

@Injectable({ providedIn: 'root' })
export class AdminStaffService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  listStaff() {
    return this.http.get<StaffDto[]>('/api/staff');
  }

  listTrainerProfiles() {
    return this.http.get<TrainerProfileSummaryDto[]>('/api/trainers/admin');
  }

  createStaff(request: CreateStaffRequest) {
    return this.auth.withCsrf(this.http.post<StaffDto>('/api/staff', request));
  }

  resetPassword(id: string) {
    return this.auth.withCsrf(
      this.http.post<ResetStaffPasswordResponse>(`/api/staff/${id}/reset-password`, {})
    );
  }

  activateStaff(id: string) {
    return this.auth.withCsrf(this.http.post<void>(`/api/staff/${id}/activate`, {}));
  }

  deactivateStaff(id: string) {
    return this.auth.withCsrf(this.http.post<void>(`/api/staff/${id}/deactivate`, {}));
  }

  deleteStaff(id: string) {
    return this.auth.withCsrf(this.http.delete<void>(`/api/staff/${id}`));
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
