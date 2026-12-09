import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { RecentMembership } from './recent-membership';

@Injectable({ providedIn: 'root' })
export class ReceptionistService {
  private http = inject(HttpClient);

  getRecent(page: number, pageSize: number) {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.http.get<RecentMembership[]>('/api/customer-memberships/recent', { params });
  }
}
