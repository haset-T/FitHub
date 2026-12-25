import { Component, HostListener, computed, inject, signal } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { CustomerDataService } from '../customer/customer-data.service';
import { CustomerThemeService } from '../customer/customer-theme.service';
import { GYM_INFO } from '../landing/gym-info.config';
import { ThemeService } from '../theme/theme.service';

@Component({
  selector: 'app-public-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './public-layout.html',
  styleUrl: './public-layout.css'
})
export class PublicLayout {
  protected readonly auth = inject(AuthService);
  protected readonly themes = inject(ThemeService);
  protected readonly customerTheme = inject(CustomerThemeService);
  protected readonly customerData = inject(CustomerDataService);
  private readonly router = inject(Router);

  protected readonly customerInitial = computed(() => {
    const name = (this.customerData.profileFullName() || this.auth.user()?.userName || '').trim();
    return name ? name.charAt(0).toUpperCase() : 'C';
  });

  protected readonly menuOpen = signal(false);
  protected readonly gymInfo = GYM_INFO;
  protected readonly hasContactInfo = Boolean(
    GYM_INFO.phone.trim() || GYM_INFO.address.trim() || GYM_INFO.openingHours.trim()
  );

  protected readonly isStaff = computed(
    () => this.auth.isReceptionist() || this.auth.isAdmin()
  );

  protected toggleMenu() {
    this.menuOpen.update(open => !open);
  }

  protected closeMenu() {
    this.menuOpen.set(false);
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    this.closeMenu();
  }

  @HostListener('window:resize')
  protected onResize() {
    if (window.innerWidth >= 900 && this.menuOpen()) {
      this.closeMenu();
    }
  }

  protected logOut() {
    this.closeMenu();
    this.auth.logout().subscribe({
      next: () => this.router.navigateByUrl('/')
    });
  }
}
