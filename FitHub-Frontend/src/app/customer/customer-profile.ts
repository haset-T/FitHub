import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';

@Component({
  selector: 'app-customer-profile',
  imports: [TranslatePipe, RouterLink],
  template: `
    <div class="customer-page-header">
      <h1>{{ 'customer.profile.title' | translate }}</h1>
      <p>{{ 'customer.profile.subtitle' | translate }}</p>
    </div>
    <div class="customer-card" style="display:flex;flex-wrap:wrap;gap:12px;align-items:center;justify-content:space-between;">
      <span>{{ 'customer.common.comingSoon' | translate }}</span>
      <a routerLink="/customer/check-ins" style="color:var(--c-accent);font-weight:600;text-decoration:none;">
        {{ 'customer.nav.checkIns' | translate }} &rarr;
      </a>
    </div>
  `
})
export class CustomerProfile {}
