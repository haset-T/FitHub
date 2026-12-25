import { Component } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

@Component({
  selector: 'app-customer-trainer',
  imports: [TranslatePipe],
  template: `
    <div class="customer-page-header">
      <h1>{{ 'customer.trainer.title' | translate }}</h1>
      <p>{{ 'customer.trainer.subtitle' | translate }}</p>
    </div>
    <div class="customer-card">{{ 'customer.common.comingSoon' | translate }}</div>
  `
})
export class CustomerTrainer {}
