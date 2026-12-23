import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { CheckInService } from './check-in.service';
import { MOCK_EXPIRING_SOON } from './mock-dashboard';
import { RecentMembership } from './recent-membership';
import { ReceptionDashboard, ReceptionistService } from './receptionist.service';
import { SellMembership } from './sell-membership';

@Component({
  selector: 'app-receptionist-overview',
  imports: [RouterLink, DecimalPipe, DatePipe, SellMembership],
  templateUrl: './receptionist-overview.html',
  styleUrl: './receptionist-overview.css'
})
export class ReceptionistOverview implements OnInit {
  private service = inject(ReceptionistService);
  private checkInService = inject(CheckInService);

  protected readonly todayEthiopia = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Africa/Addis_Ababa',
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric'
  }).format(new Date());

  protected readonly dashboard = signal<ReceptionDashboard | null>(null);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');

  protected readonly recentMemberships = signal<RecentMembership[]>([]);
  protected readonly isRecentLoading = signal(true);
  protected readonly recentError = signal('');

  protected readonly checkInsToday = signal<number | null>(null);
  protected readonly expiringSoon = MOCK_EXPIRING_SOON;
  protected readonly showSellModal = signal(false);

  protected onMembershipSold() {
    this.loadDashboard();
    this.loadRecentActivity();
  }

  ngOnInit() {
    this.loadDashboard();
    this.loadRecentActivity();
    this.loadCheckInsToday();
  }

  protected loadCheckInsToday() {
    this.checkInService.getTodayCount().subscribe({
      next: res => this.checkInsToday.set(res.count),
      error: () => this.checkInsToday.set(null)
    });
  }

  protected loadDashboard() {
    this.isLoading.set(true);
    this.errorMessage.set('');

    this.service.getDashboard().subscribe({
      next: data => {
        this.dashboard.set(data);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set("We couldn't load dashboard summary. Please try again.");
        this.isLoading.set(false);
      }
    });
  }

  protected loadRecentActivity() {
    this.isRecentLoading.set(true);
    this.recentError.set('');

    this.service.getRecent(1, 5).subscribe({
      next: items => {
        this.recentMemberships.set(items);
        this.isRecentLoading.set(false);
      },
      error: () => {
        this.recentError.set("We couldn't load recent activity. Please try again.");
        this.isRecentLoading.set(false);
      }
    });
  }
}
