import { Routes } from '@angular/router';

import { ForgotPassword } from './auth/forgot-password';
import { Login } from './auth/login';
import { Register } from './auth/register';
import { ResetPassword } from './auth/reset-password';
import { adminGuard } from './auth/admin.guard';
import { receptionistGuard } from './auth/receptionist.guard';
import { trainerGuard } from './auth/trainer.guard';
import { AdminCustomers } from './admin/admin-customers';
import { AdminDailyPrice } from './admin/admin-daily-price';
import { AdminDashboard } from './admin/admin-dashboard';
import { AdminDiscounts } from './admin/admin-discounts';
import { AdminLayout } from './admin/admin-layout';
import { AdminPackages } from './admin/admin-packages';
import { AdminMachines } from './admin/admin-machines';
import { AdminEvents } from './admin/admin-events';
import { AdminPayments } from './admin/admin-payments';
import { AdminRevenueReport } from './admin/reports/revenue/admin-revenue-report';
import { AdminMembershipReport } from './admin/reports/membership/admin-membership-report';
import { AdminTrainerReport } from './admin/reports/trainers/admin-trainer-report';
import { AdminDailyPassReport } from './admin/reports/dailypass/admin-daily-pass-report';
import { AdminDiscountReport } from './admin/reports/discounts/admin-discount-report';
import { AdminAuditLog } from './admin/audit-log/admin-audit-log';
import { AdminStaff } from './admin/admin-staff';
import { AdminAccount } from './admin/admin-account';
import { AdminPlaceholder } from './admin/admin-placeholder';
import { AdminPolicySettings } from './admin/admin-policy-settings';
import { AdminTrainers } from './admin/admin-trainers';
import { customerGuard } from './auth/customer.guard';
import { Landing } from './landing/landing';
import { MembershipPackageList } from './membership-packages/membership-package-list';
import { PaymentResult } from './payments/payment-result';
import { AboutPage } from './public/about-page';
import { ContactPage } from './public/contact-page';
import { FaqPage } from './public/faq-page';
import { PricingPage } from './public/pricing-page';
import { PublicLayout } from './public/public-layout';
import { PublicTrainersPage } from './public/trainers-page';
import { EquipmentPage } from './public/equipment-page';
import { CheckInPage } from './receptionist/check-in-page';
import { FaceCheckInPage } from './receptionist/face-check-in-page';
import { DailyPassPage } from './receptionist/daily-pass-page';
import { FollowUpsPage } from './receptionist/follow-ups-page';
import { FreezingPage } from './receptionist/freezing-page';
import { RecentMemberships } from './receptionist/recent-memberships';
import { ReceptionistOverview } from './receptionist/receptionist-overview';
import { RegisterWalkIn } from './receptionist/register-walk-in';
import { TrainersPage } from './receptionist/trainers-page';
import { StaffLayout } from './staff/staff-layout';
import { TrainerDashboard } from './trainer/trainer-dashboard';
import { TrainerClients } from './trainer/trainer-clients';
import { TrainerClientDetail } from './trainer/trainer-client-detail';
import { TrainerRadar } from './trainer/trainer-radar';
import { TrainerProfile } from './trainer/trainer-profile';
import { TrainerNotifications } from './trainer/trainer-notifications';
import { CustomerLayout } from './customer/customer-layout';
import { CustomerHome } from './customer/customer-home';
import { CustomerMembership } from './customer/customer-membership';
import { CustomerPayments } from './customer/customer-payments';
import { CustomerTrainer } from './customer/customer-trainer';
import { CustomerCheckIns } from './customer/customer-check-ins';
import { CustomerProfile } from './customer/customer-profile';
import { CustomerBuy } from './customer/customer-buy';
import { CustomerPaymentResult } from './customer/customer-payment-result';
import { MembershipRequestsPage } from './receptionist/membership-requests-page';

export const routes: Routes = [
  {
    path: '',
    component: PublicLayout,
    children: [
      { path: '', component: Landing, pathMatch: 'full' },
      { path: 'about', component: AboutPage },
      { path: 'pricing', component: PricingPage },
      { path: 'trainers', component: PublicTrainersPage },
      { path: 'payment-result', component: PaymentResult, canActivate: [customerGuard] },
      { path: 'faq', component: FaqPage },
      { path: 'contact', component: ContactPage },
      { path: 'equipment', component: EquipmentPage },
      { path: 'register', component: Register },
      { path: 'login', component: Login },
      { path: 'forgot-password', component: ForgotPassword },
      { path: 'reset-password', component: ResetPassword }
    ]
  },
  { path: 'packages', component: MembershipPackageList },
  {
    path: 'customer',
    component: CustomerLayout,
    canActivate: [customerGuard],
    children: [
      { path: '', redirectTo: 'home', pathMatch: 'full' },
      { path: 'home', component: CustomerHome },
      { path: 'membership', component: CustomerMembership },
      { path: 'payments', component: CustomerPayments },
      { path: 'trainer', component: CustomerTrainer },
      { path: 'check-ins', component: CustomerCheckIns },
      { path: 'profile', component: CustomerProfile },
      { path: 'buy', component: CustomerBuy },
      { path: 'payment-result', component: CustomerPaymentResult }
    ]
  },
  {
    path: 'trainer',
    component: StaffLayout,
    canActivate: [trainerGuard],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'dashboard', component: TrainerDashboard },
      { path: 'clients', component: TrainerClients },
      { path: 'clients/:id', component: TrainerClientDetail },
      { path: 'radar', component: TrainerRadar },
      { path: 'notifications', component: TrainerNotifications },
      { path: 'profile', component: TrainerProfile }
    ]
  },
  {
    path: 'reception',
    component: StaffLayout,
    canActivate: [receptionistGuard],
    children: [
      { path: '', component: ReceptionistOverview, pathMatch: 'full' },
      { path: 'register', component: RegisterWalkIn },
      { path: 'memberships', component: RecentMemberships },
      { path: 'daily-pass', component: DailyPassPage },
      { path: 'trainers', component: TrainersPage },
      { path: 'freezing', component: FreezingPage },
      { path: 'check-in', component: CheckInPage },
      { path: 'face-check-in', component: FaceCheckInPage },
      { path: 'follow-ups', component: FollowUpsPage },
      { path: 'membership-requests', component: MembershipRequestsPage }
    ]
  },
  {
    path: 'admin',
    component: AdminLayout,
    canActivate: [adminGuard],
    children: [
      { path: '', redirectTo: 'dashboard', pathMatch: 'full' },
      { path: 'dashboard', component: AdminDashboard },
      { path: 'trainers', component: AdminTrainers },
      { path: 'staff', component: AdminStaff },
      { path: 'staff-accounts', redirectTo: 'staff', pathMatch: 'full' },
      { path: 'customers', component: AdminCustomers },
      { path: 'packages', component: AdminPackages },
      { path: 'discounts', component: AdminDiscounts },
      { path: 'daily-price', component: AdminDailyPrice },
      { path: 'machines', component: AdminMachines },
      { path: 'events', component: AdminEvents },
      { path: 'payments', component: AdminPayments },
      { path: 'reports/revenue', component: AdminRevenueReport },
      { path: 'reports/membership', component: AdminMembershipReport },
      { path: 'reports/trainers', component: AdminTrainerReport },
      { path: 'reports/discounts', component: AdminDiscountReport },
      { path: 'reports/daily-pass', component: AdminDailyPassReport },
      { path: 'audit-log', component: AdminAuditLog },
      { path: 'settings', component: AdminPolicySettings },
      { path: 'account', component: AdminAccount }
    ]
  }
];
