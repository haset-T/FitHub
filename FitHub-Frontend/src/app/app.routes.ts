import { Routes } from '@angular/router';

import { Login } from './auth/login';
import { receptionistGuard } from './auth/receptionist.guard';
import { MembershipPackageList } from './membership-packages/membership-package-list';
import { ReceptionistHome } from './receptionist/receptionist-home';

export const routes: Routes = [
  { path: '', redirectTo: 'packages', pathMatch: 'full' },
  { path: 'packages', component: MembershipPackageList },
  { path: 'login', component: Login },
  { path: 'reception', component: ReceptionistHome, canActivate: [receptionistGuard] }
];
