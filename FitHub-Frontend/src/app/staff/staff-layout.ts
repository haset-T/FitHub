import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { StaffSidebarService } from './staff-sidebar.service';

@Component({
  selector: 'app-staff-layout',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './staff-layout.html',
  styleUrl: './staff-layout.css',
  host: {
    '(document:keydown.escape)': 'sidebar.closeMobile()'
  }
})
export class StaffLayout {
  protected readonly auth = inject(AuthService);
  protected readonly sidebar = inject(StaffSidebarService);
}
