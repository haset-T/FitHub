import { Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';

import { AuthService } from '../auth/auth.service';
import { ThemeService } from '../theme/theme.service';
import { CustomerColorTheme, CustomerThemeService } from './customer-theme.service';

@Component({
  selector: 'app-customer-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, TranslatePipe],
  templateUrl: './customer-layout.html',
  styleUrl: './customer-layout.css'
})
export class CustomerLayout {
  protected readonly auth = inject(AuthService);
  protected readonly theme = inject(ThemeService);
  protected readonly customerTheme = inject(CustomerThemeService);
  private readonly router = inject(Router);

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
}
