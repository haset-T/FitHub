import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { GYM_INFO } from './gym-info.config';

@Component({
  selector: 'app-landing',
  imports: [RouterLink],
  templateUrl: './landing.html',
  styleUrl: './landing.css'
})
export class Landing implements OnInit {
  private auth = inject(AuthService);
  private router = inject(Router);
  protected readonly gymInfo = GYM_INFO;
  protected readonly checkingAuth = signal(true);

  ngOnInit() {
    this.auth.loadCurrentUser().subscribe({
      next: user => {
        if (user?.roles.includes('Admin')) {
          this.router.navigateByUrl('/admin');
          return;
        }
        this.checkingAuth.set(false);
      },
      error: () => {
        this.checkingAuth.set(false);
      }
    });
  }

  protected scrollToHowItWorks(event: Event) {
    event.preventDefault();
    const el = document.getElementById('how-it-works');
    if (el) {
      el.scrollIntoView({ behavior: 'auto', block: 'start' });
    }
  }
}
