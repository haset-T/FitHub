import { Routes } from '@angular/router';

import { Login } from './auth/login';
import { receptionistGuard } from './auth/receptionist.guard';
import { MembershipPackageList } from './membership-packages/membership-package-list';
import { RecentMemberships } from './receptionist/recent-memberships';
import { ReceptionistOverview } from './receptionist/receptionist-overview';
import { RegisterWalkIn } from './receptionist/register-walk-in';
import { StaffLayout } from './staff/staff-layout';

export const routes: Routes = [
  { path: '', redirectTo: 'packages', pathMatch: 'full' },
  { path: 'packages', component: MembershipPackageList },
  { path: 'login', component: Login },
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
