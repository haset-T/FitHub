import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { TranslatePipe } from '@ngx-translate/core';
import { catchError, forkJoin, of } from 'rxjs';

import { AuthService } from '../auth/auth.service';
import {
  CustomerDataService,
  MyMembership,
  MyTrainer,
  TrainerRequestItem
} from '../customer/customer-data.service';

export interface PublicTrainerShift {
  id: number;
  dayOfWeek: string;
  startTime: string;
  endTime: string;
}

export interface PublicTrainer {
  id: number;
  fullName: string;
  gender: string;
  yearsOfExperience: number;
  certification: string;
  bio: string;
  photoUrl: string | null;
  shifts: PublicTrainerShift[];
  isFull: boolean;
  monthlyFee: number;
}

const DAY_ORDER = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];

@Component({
  selector: 'app-public-trainers-page',
  imports: [RouterLink, FormsModule, DecimalPipe, DatePipe, TranslatePipe],
  templateUrl: './trainers-page.html',
  styleUrls: ['./public-shared.css', './trainers-page.css']
})
export class PublicTrainersPage implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);
  private readonly customerData = inject(CustomerDataService);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly trainers = signal<PublicTrainer[]>([]);

  // Filters
  protected readonly searchQuery = signal('');
  protected readonly specialtyFilter = signal('');
  protected readonly shiftDayFilter = signal('');
  protected readonly availabilityFilter = signal<'all' | 'available' | 'full'>('all');
  protected readonly genderFilter = signal('');
  protected readonly minExpFilter = signal<number | null>(null);

  // Modal / bottom sheet
  protected readonly selectedTrainer = signal<PublicTrainer | null>(null);
  protected readonly filtersOpen = signal(false);
  protected readonly minDate = this.formatDateOffset(0);
  protected readonly maxDate = this.formatDateOffset(3);
  protected startDate = this.minDate;

  // Customer state (only loaded when logged in as Customer)
  protected readonly customerLoading = signal(false);
  protected readonly currentTrainer = signal<MyTrainer | null>(null);
  protected readonly pendingRequest = signal<TrainerRequestItem | null>(null);
  protected readonly hasActiveMembership = signal(true);

  // Booking actions
  protected readonly submitting = signal(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly actionSuccess = signal<TrainerRequestItem | null>(null);
  protected readonly chapaNotice = signal(false);

  protected readonly isLoggedIn = computed(() => Boolean(this.auth.user()));
  protected readonly isCustomer = computed(() => this.auth.isCustomer());
  protected readonly isStaff = computed(
    () => this.auth.isAdmin() || this.auth.isReceptionist() || this.auth.isTrainer()
  );

  protected readonly dayOptions = DAY_ORDER;

  protected readonly specialtyOptions = computed(() => {
    const set = new Set<string>();
    for (const t of this.trainers()) {
      const cert = t.certification?.trim();
      if (cert) set.add(cert);
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b));
  });

  protected readonly filteredTrainers = computed(() => {
    const q = this.searchQuery().trim().toLowerCase();
    const spec = this.specialtyFilter().trim().toLowerCase();
    const day = this.shiftDayFilter();
    const avail = this.availabilityFilter();
    const gender = this.genderFilter();
    const minExp = this.minExpFilter();

    return this.trainers().filter(t => {
      if (q) {
        const hay = `${t.fullName} ${t.certification ?? ''} ${t.bio ?? ''}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      if (spec && (t.certification ?? '').trim().toLowerCase() !== spec) return false;
      if (day && !t.shifts.some(s => s.dayOfWeek === day)) return false;
      if (avail === 'available' && t.isFull) return false;
      if (avail === 'full' && !t.isFull) return false;
      if (gender && t.gender !== gender) return false;
      if (minExp !== null && minExp > 0 && t.yearsOfExperience < minExp) return false;
      return true;
    });
  });

  protected readonly hasActiveFilters = computed(() =>
    Boolean(
      this.searchQuery().trim() ||
      this.specialtyFilter() ||
      this.shiftDayFilter() ||
      this.availabilityFilter() !== 'all' ||
      this.genderFilter() ||
      (this.minExpFilter() !== null && (this.minExpFilter() ?? 0) > 0)
    )
  );

  protected readonly extraFilterCount = computed(() => {
    let n = 0;
    if (this.shiftDayFilter()) n++;
    if (this.availabilityFilter() !== 'all') n++;
    if (this.genderFilter()) n++;
    if (this.minExpFilter() !== null && (this.minExpFilter() ?? 0) > 0) n++;
    return n;
  });

  protected readonly canRequestSelected = computed(() => {
    const t = this.selectedTrainer();
    if (!t || t.isFull) return false;
    if (!this.isCustomer()) return false;
    if (this.currentTrainer()) return false;
    if (this.pendingRequest()) return false;
    if (!this.hasActiveMembership()) return false;
    return true;
  });

  protected readonly returnUrlForSelected = computed(() => {
    const t = this.selectedTrainer();
    return t ? `/trainers?trainerId=${t.id}` : '/trainers';
  });

  ngOnInit() {
    this.loadTrainers();
  }

  protected loadTrainers() {
    this.loading.set(true);
    this.loadError.set(false);

    this.http.get<PublicTrainer[]>('/api/trainers').subscribe({
      next: list => {
        this.trainers.set(list ?? []);
        this.loading.set(false);

        const paramId = Number(this.route.snapshot.queryParamMap.get('trainerId'));
        if (paramId > 0) {
          const match = (list ?? []).find(x => x.id === paramId);
          if (match) {
            this.openTrainer(match, false);
          }
        }
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });

    if (this.auth.isCustomer()) {
      this.loadCustomerState();
    }
  }

  private loadCustomerState() {
    this.customerLoading.set(true);
    forkJoin({
      trainer: this.customerData.getMyTrainer().pipe(catchError(() => of(null))),
      requests: this.customerData.getMyTrainerRequests().pipe(catchError(() => of([] as TrainerRequestItem[]))),
      membership: this.customerData.getMyMemberships().pipe(catchError(() => of([] as MyMembership[])))
    }).subscribe({
      next: ({ trainer, requests, membership }) => {
        this.currentTrainer.set(trainer);
        const pending = (requests ?? []).find(r => r.status === 'Pending') ?? null;
        this.pendingRequest.set(pending);
        const hasValid = Boolean(
          (membership ?? []).some(m => m.status === 'Active' || m.status === 'Scheduled')
        );
        this.hasActiveMembership.set(hasValid);
        this.customerLoading.set(false);
      },
      error: () => this.customerLoading.set(false)
    });
  }

  protected clearFilters() {
    this.searchQuery.set('');
    this.specialtyFilter.set('');
    this.shiftDayFilter.set('');
    this.availabilityFilter.set('all');
    this.genderFilter.set('');
    this.minExpFilter.set(null);
  }

  protected openTrainer(trainer: PublicTrainer, updateUrl = true) {
    this.selectedTrainer.set(trainer);
    this.startDate = this.minDate;
    this.actionError.set(null);
    this.actionSuccess.set(null);
    this.chapaNotice.set(false);

    if (updateUrl) {
      this.router.navigate([], {
        relativeTo: this.route,
        queryParams: { trainerId: trainer.id },
        queryParamsHandling: 'merge',
        replaceUrl: true
      });
    }
  }

  protected closeModal() {
    this.selectedTrainer.set(null);
    this.actionError.set(null);
    this.chapaNotice.set(false);
    this.router.navigate([], {
      relativeTo: this.route,
      queryParams: { trainerId: null },
      queryParamsHandling: 'merge',
      replaceUrl: true
    });
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.selectedTrainer()) {
      this.closeModal();
    }
  }

  protected submitDeskRequest() {
    const t = this.selectedTrainer();
    if (!t || !this.canRequestSelected() || this.submitting()) return;

    this.submitting.set(true);
    this.actionError.set(null);
    this.chapaNotice.set(false);

    this.customerData.createMyTrainerRequest(t.id, this.startDate).subscribe({
      next: created => {
        this.submitting.set(false);
        this.actionSuccess.set(created);
        this.pendingRequest.set(created);
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        const detail = err.error?.detail || err.error?.title || 'Could not submit your trainer request.';
        this.actionError.set(detail);
      }
    });
  }

  protected onChapaClick() {
    this.actionError.set(null);
    this.chapaNotice.set(true);
  }

  protected initialsFor(name: string): string {
    const parts = (name ?? '').trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'T';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  protected shortDay(day: string): string {
    return day.slice(0, 3);
  }

  private formatDateOffset(days: number): string {
    const now = new Date();
    now.setDate(now.getDate() + days);
    const y = now.getFullYear();
    const m = String(now.getMonth() + 1).padStart(2, '0');
    const d = String(now.getDate()).padStart(2, '0');
    return `${y}-${m}-${d}`;
  }
}
