import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, switchMap } from 'rxjs';

export interface InitializeOnlinePaymentRequest {
  membershipPackageId?: number;
  startDate?: string;
  dailyPassDates?: string[];
}

export interface InitializeOnlinePaymentResponse {
  checkoutUrl: string;
  txRef: string;
}

export interface VerifyOnlinePaymentResponse {
  status: string;
  message: string;
  amountPaid?: number | null;
  currency?: string | null;
}

@Injectable({ providedIn: 'root' })
export class PaymentService {
  private http = inject(HttpClient);

  initializeChapa(request: InitializeOnlinePaymentRequest): Observable<InitializeOnlinePaymentResponse> {
    return this.withCsrf(
      this.http.post<InitializeOnlinePaymentResponse>('/api/payments/chapa/initialize', request)
    );
  }

  verifyChapa(txRef: string): Observable<VerifyOnlinePaymentResponse> {
    return this.withCsrf(
      this.http.post<VerifyOnlinePaymentResponse>('/api/payments/chapa/verify', { txRef })
    );
  }

  private withCsrf<T>(request: Observable<T>): Observable<T> {
    return this.http.get('/api/auth/csrf').pipe(switchMap(() => request));
  }
}
