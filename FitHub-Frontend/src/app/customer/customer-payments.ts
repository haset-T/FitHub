import { Component } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

@Component({
  selector: 'app-customer-payments',
  imports: [TranslatePipe],
  template: `
    <div class="customer-page-header">
      <h1>{{ 'customer.payments.title' | translate }}</h1>
      <p>{{ 'customer.payments.subtitle' | translate }}</p>
    </div>
    <div class="customer-card">{{ 'customer.common.comingSoon' | translate }}</div>
  `
})
export class CustomerPayments {}
