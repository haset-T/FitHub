import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { AuthService } from '../auth/auth.service';

export interface AdminMembershipPackageDto {
  id: number;
  name: string;
  durationInMonths: number;
  price: number;
  isActive: boolean;
}

export interface SaveMembershipPackageRequest {
  name: string;
  durationInMonths: number;
  price: number;
}

@Injectable({ providedIn: 'root' })
export class AdminPackagesService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  listAll() {
    return this.http.get<AdminMembershipPackageDto[]>('/api/membership-packages/all');
  }

  create(request: SaveMembershipPackageRequest) {
    return this.auth.withCsrf(
      this.http.post<AdminMembershipPackageDto>('/api/membership-packages', request)
    );
  }

  update(id: number, request: SaveMembershipPackageRequest) {
    return this.auth.withCsrf(
      this.http.put<AdminMembershipPackageDto>(`/api/membership-packages/${id}`, request)
    );
  }

  deactivate(id: number) {
    return this.auth.withCsrf(
      this.http.patch<AdminMembershipPackageDto>(`/api/membership-packages/${id}/deactivate`, null)
    );
  }

  reactivate(id: number) {
    return this.auth.withCsrf(
      this.http.patch<AdminMembershipPackageDto>(`/api/membership-packages/${id}/reactivate`, null)
    );
  }

  extractErrorMessage(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      if (err.status === 409) {
        return 'A package with this name already exists.';
      }
      if (err.status === 404) {
        return 'This package was not found.';
      }
      const body = err.error;
      if (body && typeof body === 'object') {
        if (typeof body.detail === 'string' && body.detail.trim()) {
          return body.detail;
        }
        if (body.errors && typeof body.errors === 'object') {
          const firstKey = Object.keys(body.errors)[0];
          const messages = firstKey ? body.errors[firstKey] : null;
          if (Array.isArray(messages) && typeof messages[0] === 'string' && messages[0].trim()) {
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
