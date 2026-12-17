import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export interface AdminDashboardAttentionDto {
  trainerAccountsWithNoProfile: number;
  trainersWithNoShifts: number;
  deactivatedStaffAccounts: number;
}

export interface AdminDashboardExpiringItemDto {
  customerFullName: string;
  packageName: string;
  endDate: string;
}

export interface AdminDashboardActivityItemDto {
  action: string;
  targetUserName: string;
  targetRole: string;
  adminUserName: string;
  createdAtUtc: string;
}

export interface AdminDashboardDto {
  activeMembers: number;
  newMembersThisMonth: number;
  expiringIn7Days: number;
  activeTrainers: number;
  revenueThisMonth: number;
  activeStaffAccounts: number;
  dailyPrice: number | null;
  trainerFee: number | null;
  activePackages: number;
  runningDiscountOffers: number;
  attention: AdminDashboardAttentionDto;
  expiringSoon: AdminDashboardExpiringItemDto[];
  recentActivity: AdminDashboardActivityItemDto[];
}

@Injectable({ providedIn: 'root' })
export class AdminDashboardService {
  private http = inject(HttpClient);

  getDashboard() {
    return this.http.get<AdminDashboardDto>('/api/admin/dashboard');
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
