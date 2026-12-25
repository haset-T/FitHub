import { Component } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

@Component({
  selector: 'app-customer-check-ins',
  imports: [TranslatePipe],
  template: `
    <div class="customer-page-header">
      <h1>{{ 'customer.checkIns.title' | translate }}</h1>
      <p>{{ 'customer.checkIns.subtitle' | translate }}</p>
    </div>
    <div class="customer-card">{{ 'customer.common.comingSoon' | translate }}</div>
  `
})
export class CustomerCheckIns {}
