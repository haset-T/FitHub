import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from '../auth/auth.service';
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
  private readonly router = inject(Router);

  protected readonly gymInfo = GYM_INFO;
  protected readonly hasContactInfo = Boolean(
    GYM_INFO.phone.trim() || GYM_INFO.address.trim() || GYM_INFO.openingHours.trim()
  );

  protected readonly isStaff = computed(
    () => this.auth.isReceptionist() || this.auth.isAdmin()
  );

  protected logOut() {
    this.auth.logout().subscribe({
      next: () => this.router.navigateByUrl('/')
    });
  }
}
