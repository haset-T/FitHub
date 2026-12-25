import { DatePipe } from '@angular/common';
import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { catchError, forkJoin, of } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import { FreezeMembershipInfo } from '../receptionist/membership-freeze.service';
import {
  CustomerDataService,
  MyCheckInItem,
  MyMembership,
  MyStreaks,
  MyTrainer
} from './customer-data.service';
import { HourglassComponent } from './hourglass.component';
import { StreakBadgeComponent } from './streak-badge.component';

export type MembershipViewState =
  | 'active'
  | 'endingSoon'
  | 'frozen'
  | 'upcoming'
  | 'expired'
  | 'none';

const RING_CIRCUMFERENCE = 2 * Math.PI * 52; // r = 52 -> ~326.73
const DAY_NAMES = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];

@Component({
  selector: 'app-customer-home',
  imports: [RouterLink, TranslatePipe, DatePipe, HourglassComponent, StreakBadgeComponent],
  templateUrl: './customer-home.html',
  styleUrl: './customer-home.css',
  host: {
    '(document:keydown.escape)': 'streakModalOpen.set(false)'
  }
})
export class CustomerHome implements OnInit, OnDestroy {
  private readonly auth = inject(AuthService);
  protected readonly data = inject(CustomerDataService);

  protected readonly ringCircumference = RING_CIRCUMFERENCE;

  // Membership + freeze section
  protected readonly membershipLoading = signal(true);
  protected readonly membershipError = signal(false);
  protected readonly memberships = signal<MyMembership[]>([]);
  protected readonly freeze = signal<FreezeMembershipInfo | null>(null);

  // Check-ins section
  protected readonly visitsLoading = signal(true);
  protected readonly visitsError = signal(false);
  protected readonly thisMonthVisits = signal(0);
  protected readonly lastVisitDate = signal<string | null>(null);
  protected readonly weeklyStreak = signal(0);

  // Trainer section
  protected readonly trainerLoading = signal(true);
  protected readonly trainerError = signal(false);
  protected readonly trainer = signal<MyTrainer | null>(null);
  protected readonly hasPendingTrainerRequest = signal(false);

  // Streaks (backend calculated)
  protected readonly streaks = signal<MyStreaks | null>(null);
  protected readonly streakModalOpen = signal(false);
  protected readonly hourglassFlipping = signal(false);

  // Animated count-up display
  protected readonly displayDays = signal(0);
  protected readonly ringReady = signal(false);
  private countTimer: ReturnType<typeof setInterval> | null = null;

  protected readonly customerName = computed(() => {
    const saved = this.data.profileFullName()?.trim();
    if (saved) {
      return saved.split(/\s+/)[0];
    }
    const fullName = this.freeze()?.customerFullName?.trim();
    if (fullName) {
      return fullName.split(/\s+/)[0];
    }
    return this.auth.user()?.userName ?? '';
  });

  protected readonly greetingKey = computed(() => {
    const hour = new Date().getHours();
    if (hour < 12) return 'customer.home.greetingMorning';
    if (hour < 18) return 'customer.home.greetingAfternoon';
    return 'customer.home.greetingEvening';
  });

  protected readonly activeMembership = computed<MyMembership | null>(() => {
    return (
      this.memberships().find(
        m => m.daysLeft !== null && m.daysLeft >= 0 && m.daysUntilStart === null
      ) ?? null
    );
  });

  protected readonly upcomingMembership = computed<MyMembership | null>(() => {
    const upcoming = this.memberships()
      .filter(m => m.daysUntilStart !== null && m.daysUntilStart > 0)
      .sort((a, b) => (a.daysUntilStart ?? 0) - (b.daysUntilStart ?? 0));
    return upcoming[0] ?? null;
  });

  protected readonly expiredMembership = computed<MyMembership | null>(() => {
    const expired = this.memberships()
      .filter(m => m.daysLeft === null && m.daysUntilStart === null && m.status !== 'Cancelled')
      .sort((a, b) => b.endDate.localeCompare(a.endDate));
    return expired[0] ?? null;
  });

  protected readonly primaryMembership = computed<MyMembership | null>(() => {
    return this.activeMembership() ?? this.upcomingMembership() ?? this.expiredMembership();
  });

  protected readonly hasScheduledRenewal = computed<boolean>(() => {
    const active = this.activeMembership();
    if (!active) return false;
    return (
      (this.freeze()?.scheduledRenewals?.length ?? 0) > 0 ||
      this.memberships().some(m => m.id !== active.id && m.daysUntilStart !== null && m.daysUntilStart > 0)
    );
  });

  protected readonly membershipState = computed<MembershipViewState>(() => {
    const active = this.activeMembership();
    if (active) {
      if (this.freeze()?.isFrozen) {
        return 'frozen';
      }
      if ((active.daysLeft ?? 0) <= 7) {
        return 'endingSoon';
      }
      return 'active';
    }
    if (this.upcomingMembership()) {
      return 'upcoming';
    }
    if (this.expiredMembership()) {
      return 'expired';
    }
    return 'none';
  });

  protected readonly targetDays = computed<number>(() => {
    const state = this.membershipState();
    const active = this.activeMembership();
    if (state === 'active' || state === 'endingSoon' || state === 'frozen') {
      return Math.max(0, active?.daysLeft ?? 0);
    }
    if (state === 'upcoming') {
      return Math.max(0, this.upcomingMembership()?.daysUntilStart ?? 0);
    }
    return 0;
  });

  protected readonly ringProgress = computed<number>(() => {
    const state = this.membershipState();
    if (state === 'expired' || state === 'none') {
      return 0;
    }
    if (state === 'upcoming') {
      return 0.12;
    }
    const active = this.activeMembership();
    if (!active) return 0;
    const total = this.daysBetween(active.startDate, active.endDate);
    if (total <= 0) return 0;
    const left = Math.max(0, active.daysLeft ?? 0);
    return Math.min(1, Math.max(0.04, left / total));
  });

  protected readonly ringDashOffset = computed<number>(() => {
    if (!this.ringReady()) {
      return RING_CIRCUMFERENCE;
    }
    return RING_CIRCUMFERENCE * (1 - this.ringProgress());
  });

  protected readonly motiveKey = computed(() => {
    switch (this.membershipState()) {
      case 'endingSoon':
        return 'customer.home.motiveEndingSoon';
      case 'frozen':
        return 'customer.home.motiveFrozen';
      case 'upcoming':
        return 'customer.home.motiveUpcoming';
      case 'expired':
        return 'customer.home.motiveExpired';
      case 'none':
        return 'customer.home.motiveNone';
      default:
        return 'customer.home.motiveActive';
    }
  });

  protected readonly statusKey = computed(() => {
    switch (this.membershipState()) {
      case 'endingSoon':
        return 'customer.home.statusEndingSoon';
      case 'frozen':
        return 'customer.home.statusFrozen';
      case 'upcoming':
        return 'customer.home.statusUpcoming';
      case 'expired':
        return 'customer.home.statusExpired';
      case 'none':
        return 'customer.home.statusNone';
      default:
        return 'customer.home.statusActive';
    }
  });

  protected readonly emphasizeRenew = computed(
    () => this.membershipState() === 'endingSoon' && !this.hasScheduledRenewal()
  );

  protected readonly trainerInitials = computed(() => {
    const name = this.trainer()?.fullName?.trim() ?? '';
    if (!name) return '?';
    const parts = name.split(/\s+/);
    return (parts[0][0] + (parts[1]?.[0] ?? '')).toUpperCase();
  });

  protected readonly trainerShiftSummary = computed(() => {
    const shifts = this.trainer()?.shifts ?? [];
    if (shifts.length === 0) return '';
    return shifts
      .slice(0, 2)
      .map(s => `${this.formatDay(s.dayOfWeek)} ${s.startTime.slice(0, 5)}–${s.endTime.slice(0, 5)}`)
      .join(' · ');
  });

  protected readonly trainerDaysLeft = computed(() => {
    const end = this.trainer()?.periodEndDate;
    if (!end) return null;
    const todayIso = new Date(Date.now() + 3 * 3600_000).toISOString().slice(0, 10);
    return Math.max(0, this.daysBetween(todayIso, end));
  });

  protected readonly trainerSandProgress = computed(() => {
    const t = this.trainer();
    if (!t?.periodEndDate) return 0.5;
    const total = Math.max(1, this.daysBetween(t.startDate, t.periodEndDate));
    const left = this.trainerDaysLeft() ?? 0;
    return Math.min(1, Math.max(0.05, left / total));
  });

  ngOnInit() {
    this.loadMembershipSection();
    this.loadVisitsSection();
    this.loadTrainerSection();
    this.loadStreaksSection();
  }

  ngOnDestroy() {
    this.clearCountTimer();
  }

  protected loadMembershipSection() {
    this.membershipLoading.set(true);
    this.membershipError.set(false);
    this.ringReady.set(false);

    forkJoin({
      memberships: this.data.getMyMemberships(),
      freeze: this.data.getMyFreeze().pipe(catchError(() => of(null)))
    }).subscribe({
      next: ({ memberships, freeze }) => {
        this.memberships.set(memberships ?? []);
        this.freeze.set(freeze);
        this.membershipLoading.set(false);
        this.triggerRenewalFlipIfNeeded();
        this.animateDays(this.targetDays());
        requestAnimationFrame(() => this.ringReady.set(true));
      },
      error: () => {
        this.membershipError.set(true);
        this.membershipLoading.set(false);
      }
    });
  }

  protected loadVisitsSection() {
    this.visitsLoading.set(true);
    this.visitsError.set(false);

    this.data.getMyCheckIns(120).subscribe({
      next: res => {
        this.thisMonthVisits.set(res.thisMonthCount ?? 0);
        const items = res.items ?? [];
        this.lastVisitDate.set(items.length > 0 ? items[0].checkInDate : null);
        this.weeklyStreak.set(this.calculateWeeklyStreak(items));
        this.visitsLoading.set(false);
      },
      error: () => {
        this.visitsError.set(true);
        this.visitsLoading.set(false);
      }
    });
  }

  protected loadTrainerSection() {
    this.trainerLoading.set(true);
    this.trainerError.set(false);

    forkJoin({
      trainer: this.data.getMyTrainer(),
      requests: this.data.getMyTrainerRequests().pipe(catchError(() => of([])))
    }).subscribe({
      next: ({ trainer, requests }) => {
        this.trainer.set(trainer);
        this.hasPendingTrainerRequest.set((requests ?? []).some(r => r.status === 'Pending'));
        this.trainerLoading.set(false);
      },
      error: () => {
        this.trainerError.set(true);
        this.trainerLoading.set(false);
      }
    });
  }

  protected loadStreaksSection() {
    this.data.getMyStreaks().subscribe({
      next: res => this.streaks.set(res),
      error: () => {}
    });
  }

  private triggerRenewalFlipIfNeeded() {
    const active = this.activeMembership();
    if (!active) return;
    try {
      const key = 'fithub-last-active-membership-id';
      const prev = Number(localStorage.getItem(key) || '0');
      if (prev && prev !== active.id) {
        this.hourglassFlipping.set(true);
        setTimeout(() => this.hourglassFlipping.set(false), 900);
      }
      localStorage.setItem(key, String(active.id));
    } catch {
      // Ignore storage errors
    }
  }

  private animateDays(target: number) {
    this.clearCountTimer();
    const prefersReduced =
      typeof window !== 'undefined' &&
      window.matchMedia('(prefers-reduced-motion: reduce)').matches;

    if (prefersReduced || target <= 0) {
      this.displayDays.set(target);
      return;
    }

    const durationMs = 650;
    const steps = 24;
    const stepMs = Math.max(16, Math.round(durationMs / steps));
    let currentStep = 0;

    this.displayDays.set(0);
    this.countTimer = setInterval(() => {
      currentStep += 1;
      if (currentStep >= steps) {
        this.displayDays.set(target);
        this.clearCountTimer();
        return;
      }
      const progress = 1 - Math.pow(1 - currentStep / steps, 3);
      this.displayDays.set(Math.round(target * progress));
    }, stepMs);
  }

  private clearCountTimer() {
    if (this.countTimer) {
      clearInterval(this.countTimer);
      this.countTimer = null;
    }
  }

  private daysBetween(startIso: string, endIso: string): number {
    const start = Date.parse(startIso);
    const end = Date.parse(endIso);
    if (Number.isNaN(start) || Number.isNaN(end)) return 0;
    return Math.max(0, Math.round((end - start) / 86_400_000));
  }

  private calculateWeeklyStreak(items: MyCheckInItem[]): number {
    if (items.length === 0) return 0;

    const weekKeys = new Set<string>();
    for (const item of items) {
      const [y, m, d] = item.checkInDate.split('-').map(Number);
      if (!y || !m || !d) continue;
      const date = new Date(Date.UTC(y, m - 1, d));
      weekKeys.add(this.mondayKey(date));
    }

    const now = new Date();
    const cursor = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate()));
    if (!weekKeys.has(this.mondayKey(cursor))) {
      cursor.setUTCDate(cursor.getUTCDate() - 7);
    }

    let streak = 0;
    while (weekKeys.has(this.mondayKey(cursor))) {
      streak += 1;
      cursor.setUTCDate(cursor.getUTCDate() - 7);
    }
    return streak;
  }

  private mondayKey(date: Date): string {
    const day = date.getUTCDay();
    const diff = day === 0 ? -6 : 1 - day;
    const monday = new Date(date.getTime());
    monday.setUTCDate(monday.getUTCDate() + diff);
    return monday.toISOString().slice(0, 10);
  }

  private formatDay(dayOfWeek: number | string): string {
    if (typeof dayOfWeek === 'number' && dayOfWeek >= 0 && dayOfWeek <= 6) {
      return DAY_NAMES[dayOfWeek];
    }
    return String(dayOfWeek).slice(0, 3);
  }
}
