import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { AuthService } from '../auth/auth.service';

export interface PolicySettingItemDto {
  key: string;
  value: string;
  isActive: boolean;
}

export interface PolicySettingGroupMetaDto {
  groupKey: string;
  lastChangedBy: string | null;
  lastChangedAtEthiopia: string | null;
}

export interface PolicySettingsResponseDto {
  settings: PolicySettingItemDto[];
  groups: PolicySettingGroupMetaDto[];
}

export interface ParsedApiError {
  message: string;
  fieldErrors: Record<string, string>;
}

@Injectable({ providedIn: 'root' })
export class AdminPolicySettingsService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly baseUrl = '/api/admin/settings';

  getSettings(): Observable<PolicySettingsResponseDto> {
    return this.http.get<PolicySettingsResponseDto>(this.baseUrl);
  }

  updateSettings(settings: Record<string, string>): Observable<PolicySettingsResponseDto> {
    return this.auth.withCsrf(
      this.http.put<PolicySettingsResponseDto>(this.baseUrl, { settings })
    );
  }

  parseError(err: unknown, fallback: string): ParsedApiError {
    if (err instanceof HttpErrorResponse && err.error && typeof err.error === 'object') {
      const body = err.error as {
        detail?: unknown;
        title?: unknown;
        errors?: Record<string, unknown>;
      };
      const fieldErrors: Record<string, string> = {};
      if (body.errors && typeof body.errors === 'object') {
        for (const [k, v] of Object.entries(body.errors)) {
          if (typeof v === 'string') {
            fieldErrors[k] = v;
          } else if (Array.isArray(v) && typeof v[0] === 'string') {
            fieldErrors[k] = v[0];
          }
        }
      }
      const message =
        typeof body.detail === 'string' && body.detail.trim()
          ? body.detail
          : typeof body.title === 'string' && body.title.trim()
            ? body.title
            : fallback;
      return { message, fieldErrors };
    }
    return { message: fallback, fieldErrors: {} };
  }
}
