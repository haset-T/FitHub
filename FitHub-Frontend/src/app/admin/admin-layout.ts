import { Component, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

import { StaffSidebarService } from '../staff/staff-sidebar.service';

@Component({
  selector: 'app-admin-layout',
  standalone: true,
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.css',
  host: {
    '(document:keydown.escape)': 'sidebar.closeMobile()'
  }
})
export class AdminLayout {
  protected readonly sidebar = inject(StaffSidebarService);

  protected readonly collapsedGroups = signal<Record<string, boolean>>({});

  protected toggleGroup(group: string) {
    this.collapsedGroups.update(current => ({
      ...current,
      [group]: !current[group]
    }));
  }

  protected isGroupCollapsed(group: string): boolean {
    return !!this.collapsedGroups()[group];
  }
}
