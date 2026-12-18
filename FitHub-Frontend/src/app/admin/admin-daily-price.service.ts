import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { catchError, map, of, throwError } from 'rxjs';

import { AuthService } from '../auth/auth.service';

export interface DailyPriceDto {
  price: number;
}

@Injectable({ providedIn: 'root' })
export class AdminDailyPriceService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  getPrice() {
    return this.http.get<DailyPriceDto>('/api/daily-price').pipe(
      map(res => res.price),
      catchError((err: unknown) => {
        if (err instanceof HttpErrorResponse && err.status === 404) {
          return of(null);
        }
        return throwError(() => err);
      })
    );
  }

  setPrice(price: number) {
    return this.auth.withCsrf(
      this.http.put<DailyPriceDto>('/api/daily-price', { price })
    );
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
