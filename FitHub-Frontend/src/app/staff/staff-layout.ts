import { Component, DestroyRef, OnInit, computed, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, interval } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import { TrainerService } from '../trainer/trainer.service';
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
export class StaffLayout implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly sidebar = inject(StaffSidebarService);
  private readonly trainerService = inject(TrainerService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly unreadBadge = computed(() => {
    const count = this.trainerService.unreadNotificationCount();
    if (count <= 0) {
      return '';
    }
    return count > 9 ? '9+' : String(count);
  });

  ngOnInit() {
    if (!this.auth.isTrainer()) {
      return;
    }

    this.trainerService.refreshUnreadNotificationCount();

    this.router.events
      .pipe(
        filter(event => event instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => {
        this.trainerService.refreshUnreadNotificationCount();
      });

    interval(60_000)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        this.trainerService.refreshUnreadNotificationCount();
      });
  }
}
