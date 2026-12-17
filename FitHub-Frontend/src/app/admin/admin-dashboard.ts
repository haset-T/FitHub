import { DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { AdminDashboardDto, AdminDashboardService } from './admin-dashboard.service';

export interface AttentionItem {
  label: string;
  countLabel: string;
  route: string;
}

const MONTH_SHORT = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'
];

@Component({
  selector: 'app-admin-dashboard',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './admin-dashboard.html',
  styleUrl: './admin-dashboard.css'
})
export class AdminDashboard implements OnInit {
  private service = inject(AdminDashboardService);

  protected readonly dashboard = signal<AdminDashboardDto | null>(null);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');

  protected readonly attentionItems = computed<AttentionItem[]>(() => {
    const data = this.dashboard();
    if (!data) {
      return [];
    }

    const items: AttentionItem[] = [];
    const { attention, dailyPrice, trainerFee } = data;

    if (attention.trainerAccountsWithNoProfile > 0) {
      items.push({
        label: 'Trainer accounts with no profile',
        countLabel: String(attention.trainerAccountsWithNoProfile),
        route: '/admin/trainers'
      });
    }
    if (attention.trainersWithNoShifts > 0) {
      items.push({
        label: 'Trainers with no shifts',
        countLabel: String(attention.trainersWithNoShifts),
        route: '/admin/trainers'
      });
    }
    if (attention.deactivatedStaffAccounts > 0) {
      items.push({
        label: 'Deactivated staff accounts',
        countLabel: String(attention.deactivatedStaffAccounts),
        route: '/admin/staff'
      });
    }
    if (dailyPrice === null) {
      items.push({
        label: 'Daily pass price is not set',
        countLabel: 'Not set',
        route: '/admin/daily-price'
      });
    }
    if (trainerFee === null) {
      items.push({
        label: 'Monthly trainer fee is not set',
        countLabel: 'Not set',
        route: '/admin/trainers'
      });
    }

    return items;
  });

  ngOnInit() {
    this.loadDashboard();
  }

  protected loadDashboard() {
    this.isLoading.set(true);
    this.errorMessage.set('');

    this.service.getDashboard().subscribe({
      next: data => {
        this.dashboard.set(data);
        this.isLoading.set(false);
      },
      error: err => {
        this.errorMessage.set(
          this.service.extractErrorMessage(err, "We couldn't load the admin dashboard. Please try again.")
        );
        this.isLoading.set(false);
      }
    });
  }

  protected formatEndDate(dateStr: string): string {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateStr.trim());
    if (!match) {
      return dateStr;
    }
    const year = Number(match[1]);
    const monthIndex = Number(match[2]) - 1;
    const day = Number(match[3]);
    const month = MONTH_SHORT[monthIndex] ?? '';
    return `${day} ${month} ${year}`;
  }

  protected formatDaysLeft(dateStr: string): string {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(dateStr.trim());
    if (!match) {
      return '';
    }
    const endUtcMs = Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]));
    const todayParts = new Intl.DateTimeFormat('en-CA', {
      timeZone: 'Africa/Addis_Ababa',
      year: 'numeric',
      month: '2-digit',
      day: '2-digit'
    }).format(new Date());
    const todayMatch = /^(\d{4})-(\d{2})-(\d{2})$/.exec(todayParts);
    if (!todayMatch) {
      return '';
    }
    const todayUtcMs = Date.UTC(Number(todayMatch[1]), Number(todayMatch[2]) - 1, Number(todayMatch[3]));
    const diffDays = Math.round((endUtcMs - todayUtcMs) / 86_400_000);

    if (diffDays < 0) {
      return 'Ended';
    }
    if (diffDays === 0) {
      return 'Ends today';
    }
    if (diffDays === 1) {
      return '1 day left';
    }
    return `${diffDays} days left`;
  }

  protected formatActivityTime(utcString: string): string {
    const trimmed = utcString.trim();
    const hasOffset = /(?:Z|[+-]\d{2}:?\d{2})$/i.test(trimmed);
    const normalized = hasOffset ? trimmed : `${trimmed}Z`;
    const date = new Date(normalized);
    if (Number.isNaN(date.getTime())) {
      return utcString;
    }

    const parts = new Intl.DateTimeFormat('en-GB', {
      timeZone: 'Africa/Addis_Ababa',
      day: 'numeric',
      month: 'short',
      year: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
      hour12: false
    }).formatToParts(date);

    const get = (type: string) => parts.find(p => p.type === type)?.value ?? '';
    return `${get('day')} ${get('month')} ${get('year')}, ${get('hour')}:${get('minute')}`;
  }

  protected formatActionLabel(action: string): string {
    switch (action) {
      case 'Create':
        return 'Created';
      case 'Deactivate':
        return 'Deactivated';
      case 'Activate':
        return 'Activated';
      case 'ResetPassword':
        return 'Password reset';
      case 'Delete':
        return 'Deleted';
      default:
        return action;
    }
  }

  protected actionTone(action: string): 'create' | 'activate' | 'warn' | 'danger' | 'neutral' {
    switch (action) {
      case 'Create':
        return 'create';
      case 'Activate':
        return 'activate';
      case 'ResetPassword':
        return 'warn';
      case 'Deactivate':
      case 'Delete':
        return 'danger';
      default:
        return 'neutral';
    }
  }
}
