import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';

import { AuthService } from '../auth/auth.service';
import { ThemeService } from '../theme/theme.service';
import { CustomerDataService } from './customer-data.service';
import { CustomerColorTheme, CustomerThemeService } from './customer-theme.service';

const SIDEBAR_STORAGE_KEY = 'fithub-customer-sidebar-collapsed';

@Component({
  selector: 'app-customer-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslatePipe],
  templateUrl: './customer-layout.html',
  styleUrl: './customer-layout.css'
})
export class CustomerLayout implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly customerTheme = inject(CustomerThemeService);
  protected readonly data = inject(CustomerDataService);
  private readonly router = inject(Router);

  protected readonly collapsed = signal(this.readCollapsed());
  protected readonly displayName = computed(
    () => this.data.profileFullName() || this.auth.user()?.userName || ''
  );
  protected readonly userInitial = computed(() => {
    const name = this.displayName().trim();
    return name ? name.charAt(0).toUpperCase() : '?';
  });

  ngOnInit() {
    this.data.getMyProfile().subscribe({ error: () => {} });
  }

  protected toggleSidebar() {
    const next = !this.collapsed();
    this.collapsed.set(next);

    try {
      localStorage.setItem(SIDEBAR_STORAGE_KEY, String(next));
    } catch {
      // Ignore storage errors so the toggle still works for this session.
    }
  }

  protected selectTheme(palette: CustomerColorTheme) {
    this.customerTheme.setTheme(palette);
  }

  protected toggleMode() {
    this.theme.toggle();
  }

  protected logOut() {
    this.auth.logout().subscribe({
      next: () => this.router.navigateByUrl('/login'),
      error: () => this.router.navigateByUrl('/login')
    });
  }

  private readCollapsed(): boolean {
    try {
      return localStorage.getItem(SIDEBAR_STORAGE_KEY) === 'true';
    } catch {
      return false;
    }
  }
}
