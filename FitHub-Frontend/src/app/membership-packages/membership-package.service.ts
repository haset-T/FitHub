import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { MembershipPackage } from './membership-package';

@Injectable({ providedIn: 'root' })
export class MembershipPackageService {
  private http = inject(HttpClient);

  getActive() {
    return this.http.get<MembershipPackage[]>('/api/membership-packages');
  }
}
