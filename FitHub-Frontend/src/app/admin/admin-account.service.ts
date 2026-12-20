import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';

import { AuthService } from '../auth/auth.service';

export interface AccountProfileDto {
  id: string;
  fullName: string;
  userName: string;
  email: string;
  role: string;
}

export interface ChangePasswordPayload {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
}

export interface ParsedAccountError {
  message: string;
  fieldErrors: Record<string, string>;
}

@Injectable({ providedIn: 'root' })
export class AdminAccountService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly baseUrl = '/api/account';

  getMe(): Observable<AccountProfileDto> {
    return this.http.get<AccountProfileDto>(`${this.baseUrl}/me`);
  }

  updateProfile(fullName: string): Observable<AccountProfileDto> {
    return this.auth.withCsrf(
      this.http.put<AccountProfileDto>(`${this.baseUrl}/profile`, { fullName })
    );
  }

  changePassword(payload: ChangePasswordPayload): Observable<{ message: string }> {
    return this.auth.withCsrf(
      this.http.post<{ message: string }>(`${this.baseUrl}/password`, payload)
    ).pipe(
      // Refresh CSRF token after cookie re-issue so the next write works without reloading
      switchMap(res => this.http.get('/api/auth/csrf').pipe(switchMap(() => [res])))
    );
  }

  parseError(err: unknown, fallback: string): ParsedAccountError {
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
