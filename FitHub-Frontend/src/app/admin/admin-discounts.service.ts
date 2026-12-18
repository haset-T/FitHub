import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { AuthService } from '../auth/auth.service';
import { AdminMembershipPackageDto } from './admin-packages.service';

export type DiscountOfferStatus = 'upcoming' | 'running' | 'ended';
export type DiscountStatusFilter = 'all' | DiscountOfferStatus;

export interface DiscountOfferPackageDto {
  membershipPackageId: number;
  packageName: string;
  percentage: number;
}

export interface DiscountOfferAdminDto {
  id: number;
  name: string;
  startDate: string;
  endDate: string;
  status: DiscountOfferStatus;
  packages: DiscountOfferPackageDto[];
}

export interface SaveDiscountOfferPackageRequest {
  membershipPackageId: number;
  percentage: number;
}

export interface SaveDiscountOfferRequest {
  name: string;
  startDate: string;
  endDate: string;
  packages: SaveDiscountOfferPackageRequest[];
}

@Injectable({ providedIn: 'root' })
export class AdminDiscountsService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  listOffers(status: DiscountStatusFilter = 'all') {
    let params = new HttpParams();
    if (status !== 'all') {
      params = params.set('status', status);
    }
    return this.http.get<DiscountOfferAdminDto[]>('/api/discount-offers', { params });
  }

  listPackages() {
    return this.http.get<AdminMembershipPackageDto[]>('/api/membership-packages/all');
  }

  createOffer(request: SaveDiscountOfferRequest) {
    return this.auth.withCsrf(
      this.http.post<unknown>('/api/discount-offers', request)
    );
  }

  updateOffer(id: number, request: SaveDiscountOfferRequest) {
    return this.auth.withCsrf(
      this.http.put<DiscountOfferAdminDto>(`/api/discount-offers/${id}`, request)
    );
  }

  endOffer(id: number) {
    return this.auth.withCsrf(
      this.http.patch<DiscountOfferAdminDto>(`/api/discount-offers/${id}/end`, null)
    );
  }

  deleteOffer(id: number) {
    return this.auth.withCsrf(
      this.http.delete<void>(`/api/discount-offers/${id}`)
    );
  }

  extractErrorMessage(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      if (err.status === 404) {
        return 'This discount offer was not found.';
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
