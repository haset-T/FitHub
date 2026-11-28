import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { MembershipPackage } from './membership-package';

@Injectable({ providedIn: 'root' })
export class MembershipPackageService {
  private http = inject(HttpClient);
  private url = '/api/membership-packages';

  getActive() {
    return this.http.get<MembershipPackage[]>(this.url);
  }

  create(request: Omit<MembershipPackage, 'id'>) {
    return this.http.post<MembershipPackage>(this.url, request);
  }
}
