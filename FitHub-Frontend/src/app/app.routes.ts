import { Routes } from '@angular/router';

import { Login } from './auth/login';
import { Register } from './auth/register';
import { receptionistGuard } from './auth/receptionist.guard';
import { Landing } from './landing/landing';
import { MembershipPackageList } from './membership-packages/membership-package-list';
import { RecentMemberships } from './receptionist/recent-memberships';
import { ReceptionistOverview } from './receptionist/receptionist-overview';
import { RegisterWalkIn } from './receptionist/register-walk-in';
import { StaffLayout } from './staff/staff-layout';

export const routes: Routes = [
  { path: '', component: Landing, pathMatch: 'full' },
  { path: 'packages', component: MembershipPackageList },
  { path: 'login', component: Login },
  { path: 'register', component: Register },
  {
    path: 'reception',
    component: StaffLayout,
    canActivate: [receptionistGuard],
    children: [
      { path: '', component: ReceptionistOverview, pathMatch: 'full' },
      { path: 'register', component: RegisterWalkIn },
      { path: 'memberships', component: RecentMemberships }
    ]
  }
];
