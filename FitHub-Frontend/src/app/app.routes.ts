import { Routes } from '@angular/router';

import { Login } from './auth/login';
import { MembershipPackageList } from './membership-packages/membership-package-list';

export const routes: Routes = [
  { path: '', redirectTo: 'packages', pathMatch: 'full' },
  { path: 'packages', component: MembershipPackageList },
  { path: 'login', component: Login }
];
