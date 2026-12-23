import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, of, switchMap, tap } from 'rxjs';

export interface CurrentUser {
  userName: string;
  roles: string[];
}

export interface RegisterPayload {
  userName: string;
  password: string;
  fullName: string;
  phone: string;
  email: string;
}

export interface ResetPasswordPayload {
  email: string;
  token: string;
  newPassword: string;
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private http = inject(HttpClient);
  private currentUser = signal<CurrentUser | null>(null);

  readonly user = this.currentUser.asReadonly();
  readonly isAdmin = computed(() => this.currentUser()?.roles.includes('Admin') ?? false);
  readonly isReceptionist = computed(() => this.currentUser()?.roles.includes('Receptionist') ?? false);
  readonly isTrainer = computed(() => this.currentUser()?.roles.includes('Trainer') ?? false);
  readonly isCustomer = computed(() => this.currentUser()?.roles.includes('Customer') ?? false);

  // Remembers who is logged in after a refresh
  loadCurrentUser() {
    return this.http.get<CurrentUser>('/api/auth/me').pipe(
      tap(user => this.currentUser.set(user)),
      catchError(() => {
        this.currentUser.set(null);
        return of(null);
      })
    );
  }

  login(userName: string, password: string) {
    const request = this.http.post<CurrentUser>('/api/auth/login', { userName, password });

    return this.withCsrf(request).pipe(tap(user => this.currentUser.set(user)));
  }

  register(payload: RegisterPayload) {
    const request = this.http.post<CurrentUser>('/api/auth/register', payload);

    return this.withCsrf(request);
  }

  forgotPassword(email: string) {
    const request = this.http.post<{ message: string }>('/api/auth/forgot-password', { email });

    return this.withCsrf(request);
  }

  resetPassword(payload: ResetPasswordPayload) {
    const request = this.http.post<{ message: string }>('/api/auth/reset-password', payload);

    return this.withCsrf(request);
  }

  logout() {
    const request = this.http.post<void>('/api/auth/logout', {});

    return this.withCsrf(request).pipe(tap(() => this.currentUser.set(null)));
  }

  // Gets a fresh CSRF token, then sends the request
  withCsrf<T>(request: Observable<T>) {
    return this.http.get('/api/auth/csrf').pipe(switchMap(() => request));
  }
}
