import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from './auth/auth.service';
import { StaffSidebarService } from './staff/staff-sidebar.service';
import { ThemeService } from './theme/theme.service';
import { TrainerService } from './trainer/trainer.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './app.html',
  styleUrl: './app.css'
})
export class App implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly themes = inject(ThemeService);
  protected readonly sidebar = inject(StaffSidebarService);
  protected readonly router = inject(Router);
  private readonly trainerService = inject(TrainerService);
  protected readonly logoutError = signal('');

  protected readonly trainerUnreadBadge = computed(() => {
    const count = this.trainerService.unreadNotificationCount();
    if (count <= 0) {
      return '';
    }
    return count > 9 ? '9+' : String(count);
  });

  protected isCustomerRoute(): boolean {
    const path = this.router.url.split('#')[0].split('?')[0];
    return path === '/customer' || path.startsWith('/customer/');
  }

  protected isPublicRoute(): boolean {
    const path = this.router.url.split('#')[0].split('?')[0];
    return (
      path === '/' ||
      path === '/about' ||
      path === '/pricing' ||
      path === '/trainers' ||
      path === '/equipment' ||
      path === '/faq' ||
      path === '/contact' ||
      path === '/register' ||
      path === '/login' ||
      path === '/forgot-password' ||
      path === '/reset-password'
    );
  }

  ngOnInit() {
    this.auth.loadCurrentUser().subscribe();
  }

  logOut() {
    this.logoutError.set('');

    this.auth.logout().subscribe({
      next: () => this.router.navigateByUrl('/login'),
      error: () => this.logoutError.set("We couldn't log you out. Please refresh and try again.")
    });
  }
}
