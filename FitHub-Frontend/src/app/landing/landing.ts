import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

import { GYM_INFO } from './gym-info.config';

@Component({
  selector: 'app-landing',
  imports: [RouterLink],
  templateUrl: './landing.html',
  styleUrl: './landing.css'
})
export class Landing {
  protected readonly gymInfo = GYM_INFO;

  protected scrollToHowItWorks(event: Event) {
    event.preventDefault();
    const el = document.getElementById('how-it-works');
    if (el) {
      el.scrollIntoView({ behavior: 'auto', block: 'start' });
    }
  }
}
