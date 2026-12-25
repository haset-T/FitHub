import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';

@Component({
  selector: 'app-customer-membership',
  imports: [TranslatePipe, RouterLink],
  template: `
    <div class="customer-page-header" style="display:flex;flex-wrap:wrap;gap:12px;align-items:flex-start;justify-content:space-between;">
      <div>
        <h1>{{ 'customer.membership.title' | translate }}</h1>
        <p>{{ 'customer.membership.subtitle' | translate }}</p>
      </div>
      <a
        routerLink="/packages"
        style="display:inline-flex;align-items:center;gap:8px;padding:10px 16px;border-radius:12px;background:var(--c-accent);color:var(--c-accent-contrast);font-weight:700;text-decoration:none;white-space:nowrap;"
      >
        {{ 'customer.membership.browsePackages' | translate }} &rarr;
      </a>
    </div>
    <div class="customer-card">{{ 'customer.common.comingSoon' | translate }}</div>
  `
})
export class CustomerMembership {}
