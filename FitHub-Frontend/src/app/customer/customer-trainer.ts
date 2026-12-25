import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';
import { catchError, forkJoin, of } from 'rxjs';

import {
  CustomerDataService,
  CustomerTrainerOption,
  MyTrainer,
  TrainerRequestItem
} from './customer-data.service';

const DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

@Component({
  selector: 'app-customer-trainer',
  imports: [TranslatePipe, DatePipe, DecimalPipe, FormsModule],
  template: `
    <div class="customer-page-header reveal" style="--i: 0">
      <h1>{{ 'customer.trainer.title' | translate }}</h1>
      <p>{{ 'customer.trainer.subtitle' | translate }}</p>
    </div>

    @if (loading()) {
      <div class="customer-card skeleton-card" aria-busy="true">
        <div class="skeleton sk-line w-40"></div>
        <div class="skeleton sk-big"></div>
      </div>
    } @else if (loadError()) {
      <div class="customer-card error-card" role="alert">
        <p>{{ 'customer.trainer.loadError' | translate }}</p>
        <button type="button" class="retry-btn" (click)="load()">
          {{ 'customer.common.retry' | translate }}
        </button>
      </div>
    } @else {
      @if (feedbackMsg()) {
        <div class="banner success" role="status">{{ feedbackMsg() }}</div>
      }
      @if (actionError()) {
        <div class="banner error" role="alert">{{ actionError() }}</div>
      }

      <!-- Assigned Trainer -->
      @if (trainer(); as t) {
        <section class="customer-card trainer-hero reveal" style="--i: 1">
          <div class="profile-row">
            @if (t.photoUrl) {
              <img class="photo" [src]="t.photoUrl" [alt]="t.fullName" />
            } @else {
              <span class="avatar" aria-hidden="true">{{ initialsFor(t.fullName) }}</span>
            }
            <div class="info">
              <h2>{{ t.fullName }}</h2>
              <p class="exp">
                {{ 'customer.trainer.experience' | translate: { years: t.yearsOfExperience } }}
                @if (t.certification) {
                  <span> &middot; {{ t.certification }}</span>
                }
              </p>
              <p class="period">
                <span>{{ 'customer.trainer.period' | translate }}:</span>
                <strong>
                  {{ t.startDate | date: 'MMM d, y' }} &rarr;
                  @if (t.periodEndDate) {
                    {{ t.periodEndDate | date: 'MMM d, y' }}
                  } @else {
                    {{ 'customer.trainer.periodOngoing' | translate }}
                  }
                </strong>
              </p>
            </div>
          </div>

          @if (t.bio) {
            <p class="bio">{{ t.bio }}</p>
          }

          <div class="shifts-block">
            <h3>{{ 'customer.trainer.shifts' | translate }}</h3>
            @if (t.shifts.length === 0) {
              <p class="muted">{{ 'customer.trainer.noShifts' | translate }}</p>
            } @else {
              <ul class="shift-list">
                @for (s of t.shifts; track s.id) {
                  <li>
                    <strong>{{ formatDay(s.dayOfWeek) }}</strong>
                    <span>{{ s.startTime.slice(0, 5) }} &ndash; {{ s.endTime.slice(0, 5) }}</span>
                  </li>
                }
              </ul>
            }
          </div>
        </section>
      } @else {
        <!-- Pending Trainer Request Card -->
        @if (pendingRequest(); as req) {
          <section class="customer-card pending-card reveal" style="--i: 1">
            <div class="pending-head">
              <div>
                <span class="pill warn">Pending Desk Payment</span>
                <h2>{{ req.trainerFullName }}</h2>
              </div>
              <strong class="ref-code">{{ req.referenceCode }}</strong>
            </div>
            <div class="pending-meta">
              <span>Period: <strong>{{ req.requestedStartDate | date: 'MMM d, y' }} &rarr; {{ req.periodEndDate | date: 'MMM d, y' }}</strong></span>
              <span>Fee: <strong>{{ req.feeAmount | number: '1.2-2' }} {{ req.currency }}</strong></span>
              <span>Expires: <strong>{{ req.expiresAtUtc | date: 'MMM d, y · h:mm a' : '+0300' }}</strong></span>
            </div>
            <p class="muted">Visit reception with your reference code to pay and activate your trainer.</p>
            <button type="button" class="ghost-btn danger" [disabled]="submitting()" (click)="cancelRequest(req.id)">
              Cancel request
            </button>
          </section>
        }

        <!-- Browse Trainers -->
        <section class="browse-section reveal" style="--i: 2">
          <div class="browse-head">
            <h2>Browse Trainers</h2>
            <input
              type="search"
              class="filter-input"
              [(ngModel)]="specialtyFilter"
              placeholder="Filter by specialty..."
              (ngModelChange)="filterChanged()"
            />
          </div>

          @if (filteredTrainers().length === 0) {
            <div class="customer-card empty-card">
              <h3>No trainers match</h3>
              <p>{{ 'customer.trainer.emptyDesc' | translate }}</p>
            </div>
          } @else {
            <div class="trainer-grid">
              @for (opt of filteredTrainers(); track opt.id) {
                <article class="customer-card option-card" [class.is-selected]="selectedTrainerId() === opt.id">
                  <div class="opt-top">
                    @if (opt.photoUrl) {
                      <img class="opt-photo" [src]="opt.photoUrl" [alt]="opt.fullName" />
                    } @else {
                      <span class="opt-avatar" aria-hidden="true">{{ initialsFor(opt.fullName) }}</span>
                    }
                    <div class="opt-info">
                      <strong>{{ opt.fullName }}</strong>
                      <span class="opt-spec">{{ opt.certification || 'Personal Trainer' }}</span>
                      <span class="opt-exp">{{ opt.yearsOfExperience }} yrs exp</span>
                    </div>
                  </div>

                  <div class="opt-meta">
                    <span class="pill" [class.full]="opt.isFull">
                      {{ opt.isFull ? 'Full' : opt.activeClientCount + '/' + opt.maxClients + ' clients' }}
                    </span>
                    <strong class="opt-fee">{{ opt.monthlyFee | number: '1.2-2' }} ETB / 30 days</strong>
                  </div>

                  @if (opt.shifts.length > 0) {
                    <p class="opt-shifts">
                      @for (s of opt.shifts.slice(0, 3); track s.id; let last = $last) {
                        <span>{{ formatDay(s.dayOfWeek).slice(0, 3) }} {{ s.startTime.slice(0, 5) }}&ndash;{{ s.endTime.slice(0, 5) }}</span>@if (!last) {<span> &middot; </span>}
                      }
                    </p>
                  }

                  @if (!pendingRequest()) {
                    <button
                      type="button"
                      class="select-btn"
                      [disabled]="opt.isFull || submitting()"
                      (click)="selectTrainer(opt.id)"
                    >
                      {{ opt.isFull ? 'Currently Full' : (selectedTrainerId() === opt.id ? 'Selected' : 'Choose Trainer') }}
                    </button>
                  }
                </article>
              }
            </div>
          }

          @if (selectedTrainer() && !pendingRequest()) {
            <div class="customer-card checkout-card reveal" style="--i: 1">
              <h3>Confirm Trainer Request — {{ selectedTrainer()!.fullName }}</h3>
              <p class="freeze-warn">
                Note: Freezing your gym membership does not automatically pause a 30-day trainer subscription.
              </p>
              <label class="date-label">
                <span>Start date (today to 3 days ahead)</span>
                <input type="date" [min]="minDate" [max]="maxDate" [(ngModel)]="startDate" [disabled]="submitting()" />
              </label>
              <div class="btn-row">
                <button type="button" class="primary-btn" [disabled]="submitting()" (click)="submitDeskRequest()">
                  {{ submitting() ? 'Sending request...' : 'Pay at the desk' }}
                </button>
                <button type="button" class="ghost-btn" [disabled]="submitting()" (click)="selectedTrainerId.set(null)">
                  Cancel
                </button>
              </div>
            </div>
          }
        </section>
      }
    }
  `,
  styles: `
    .trainer-hero { display: flex; flex-direction: column; gap: 18px; max-width: 720px; }
    .profile-row { display: flex; flex-wrap: wrap; align-items: center; gap: 18px; }
    .photo, .avatar { width: 84px; height: 84px; border-radius: 20px; object-fit: cover; flex-shrink: 0; }
    .avatar { display: inline-flex; align-items: center; justify-content: center; background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); font-size: 1.7rem; font-weight: 800; }
    .info h2 { margin: 0 0 6px; font-size: 1.45rem; font-weight: 800; color: var(--c-text); }
    .exp { margin: 0 0 6px; font-size: 0.92rem; color: var(--c-accent); font-weight: 600; }
    .period { margin: 0; font-size: 0.88rem; color: var(--c-muted); display: flex; flex-wrap: wrap; gap: 6px; }
    .period strong { color: var(--c-text); }
    .bio { margin: 0; line-height: 1.55; color: var(--c-muted); }
    .shifts-block { padding-top: 14px; border-top: 1px solid var(--c-border); }
    .shifts-block h3 { margin: 0 0 10px; font-size: 1rem; font-weight: 800; color: var(--c-text); }
    .shift-list { list-style: none; padding: 0; margin: 0; display: grid; grid-template-columns: repeat(auto-fit, minmax(180px, 1fr)); gap: 10px; }
    .shift-list li { display: flex; align-items: center; justify-content: space-between; gap: 8px; padding: 10px 12px; border-radius: 12px; border: 1px solid var(--c-border); background: var(--c-accent-soft); }
    .pending-card { margin-bottom: 18px; display: flex; flex-direction: column; gap: 12px; border-color: rgba(245, 158, 11, 0.45); }
    .pending-head { display: flex; flex-wrap: wrap; justify-content: space-between; align-items: flex-start; gap: 10px; }
    .pending-head h2 { margin: 6px 0 0; font-size: 1.25rem; color: var(--c-text); }
    .ref-code { font-family: monospace; font-size: 1.05rem; color: var(--c-accent); padding: 4px 10px; border-radius: 8px; background: var(--c-accent-soft); }
    .pending-meta { display: flex; flex-wrap: wrap; gap: 16px; font-size: 0.88rem; color: var(--c-muted); }
    .pending-meta strong { color: var(--c-text); }
    .browse-section { display: flex; flex-direction: column; gap: 14px; }
    .browse-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 10px; }
    .browse-head h2 { margin: 0; font-size: 1.15rem; font-weight: 800; color: var(--c-text); }
    .filter-input { padding: 9px 12px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-card); color: var(--c-text); min-width: 210px; }
    .trainer-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 14px; }
    .option-card { display: flex; flex-direction: column; gap: 12px; }
    .option-card.is-selected { border-color: var(--c-accent); background: var(--c-accent-soft); }
    .opt-top { display: flex; align-items: center; gap: 12px; }
    .opt-photo, .opt-avatar { width: 52px; height: 52px; border-radius: 14px; object-fit: cover; flex-shrink: 0; }
    .opt-avatar { display: inline-flex; align-items: center; justify-content: center; background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); font-weight: 800; }
    .opt-info { display: flex; flex-direction: column; gap: 2px; min-width: 0; }
    .opt-info strong { color: var(--c-text); font-size: 1rem; }
    .opt-spec { color: var(--c-accent); font-size: 0.82rem; font-weight: 600; }
    .opt-exp { color: var(--c-muted); font-size: 0.8rem; }
    .opt-meta { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; }
    .opt-fee { font-size: 0.9rem; color: var(--c-text); }
    .opt-shifts { margin: 0; font-size: 0.78rem; color: var(--c-muted); }
    .pill { padding: 3px 9px; border-radius: 999px; font-size: 0.72rem; font-weight: 700; background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); }
    .pill.warn { background: rgba(245, 158, 11, 0.16); color: #f59e0b; border-color: rgba(245, 158, 11, 0.35); }
    .pill.full { background: rgba(239, 68, 68, 0.14); color: var(--c-danger); border-color: rgba(239, 68, 68, 0.3); }
    .select-btn { width: 100%; padding: 9px 14px; border-radius: 10px; border: 1px solid var(--c-accent); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; cursor: pointer; }
    .select-btn:disabled { opacity: 0.5; cursor: not-allowed; }
    .checkout-card { margin-top: 8px; display: flex; flex-direction: column; gap: 12px; border-color: var(--c-accent); }
    .checkout-card h3 { margin: 0; font-size: 1.05rem; color: var(--c-text); }
    .freeze-warn { margin: 0; padding: 10px 12px; border-radius: 10px; background: rgba(245, 158, 11, 0.12); color: #f59e0b; font-size: 0.85rem; font-weight: 600; }
    .date-label { display: flex; flex-direction: column; gap: 6px; font-size: 0.84rem; font-weight: 600; color: var(--c-muted); max-width: 260px; }
    input[type='date'] { padding: 9px 12px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-bg); color: var(--c-text); font: inherit; }
    .btn-row { display: flex; flex-wrap: wrap; gap: 10px; }
    .primary-btn { padding: 10px 16px; border-radius: 12px; border: 1px solid var(--c-accent); background: var(--c-accent); color: var(--c-accent-contrast); font-weight: 700; cursor: pointer; }
    .ghost-btn { padding: 10px 14px; border-radius: 12px; border: 1px solid var(--c-border); background: transparent; color: var(--c-text); font-weight: 700; cursor: pointer; align-self: flex-start; }
    .ghost-btn.danger { color: var(--c-danger); }
    .banner { padding: 10px 12px; border-radius: 10px; margin-bottom: 14px; font-weight: 600; font-size: 0.88rem; }
    .banner.success { background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); }
    .banner.error { background: rgba(239, 68, 68, 0.14); color: var(--c-danger); border: 1px solid rgba(239, 68, 68, 0.3); }
    .muted { margin: 0; color: var(--c-muted); font-size: 0.88rem; }
    .empty-card { text-align: center; padding: 30px 20px; }
    .error-card { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; }
    .error-card p { margin: 0; color: var(--c-danger); font-weight: 600; }
    .retry-btn { padding: 8px 14px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; cursor: pointer; }
    .skeleton-card { display: flex; flex-direction: column; gap: 12px; }
    .skeleton { border-radius: 10px; background: var(--c-card-hover); height: 14px; }
    .sk-big { height: 76px; }
    .w-40 { width: 40%; }
    .reveal { animation: fadeUp 0.4s ease both; animation-delay: calc(var(--i, 0) * 60ms); }
    @keyframes fadeUp { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: translateY(0); } }
    @media (prefers-reduced-motion: reduce) { .reveal { animation: none; } }
  `
})
export class CustomerTrainer implements OnInit {
  private readonly data = inject(CustomerDataService);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly trainer = signal<MyTrainer | null>(null);
  protected readonly availableTrainers = signal<CustomerTrainerOption[]>([]);
  protected readonly requests = signal<TrainerRequestItem[]>([]);
  protected readonly selectedTrainerId = signal<number | null>(null);
  protected readonly submitting = signal(false);
  protected readonly feedbackMsg = signal('');
  protected readonly actionError = signal('');

  protected specialtyFilter = '';
  protected readonly minDate = this.toIsoDate(new Date());
  protected readonly maxDate = this.toIsoDate(new Date(Date.now() + 3 * 86_400_000));
  protected startDate = this.minDate;

  private readonly specialtyTerm = signal('');

  protected readonly pendingRequest = computed<TrainerRequestItem | null>(
    () => this.requests().find(r => r.status === 'Pending') ?? null
  );

  protected readonly filteredTrainers = computed(() => {
    const term = this.specialtyTerm().trim().toLowerCase();
    const list = this.availableTrainers();
    if (!term) return list;
    return list.filter(t => (t.certification ?? '').toLowerCase().includes(term));
  });

  protected readonly selectedTrainer = computed<CustomerTrainerOption | null>(
    () => this.availableTrainers().find(t => t.id === this.selectedTrainerId()) ?? null
  );

  ngOnInit() {
    this.load();
  }

  protected load() {
    this.loading.set(true);
    this.loadError.set(false);
    forkJoin({
      trainer: this.data.getMyTrainer().pipe(catchError(() => of(null))),
      available: this.data.getAvailableTrainers(),
      requests: this.data.getMyTrainerRequests().pipe(catchError(() => of([])))
    }).subscribe({
      next: ({ trainer, available, requests }) => {
        this.trainer.set(trainer);
        this.availableTrainers.set(available ?? []);
        this.requests.set(requests ?? []);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }

  protected filterChanged() {
    this.specialtyTerm.set(this.specialtyFilter);
  }

  protected selectTrainer(id: number) {
    this.selectedTrainerId.set(id);
    this.actionError.set('');
    this.feedbackMsg.set('');
  }

  protected submitDeskRequest() {
    const id = this.selectedTrainerId();
    if (!id || this.submitting()) return;
    this.submitting.set(true);
    this.actionError.set('');
    this.feedbackMsg.set('');

    this.data.createMyTrainerRequest(id, this.startDate).subscribe({
      next: req => {
        this.submitting.set(false);
        this.selectedTrainerId.set(null);
        this.feedbackMsg.set(`Request ${req.referenceCode} created. Pay at reception to activate.`);
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.actionError.set(err.error?.detail ?? 'Could not create trainer request.');
      }
    });
  }

  protected cancelRequest(id: number) {
    if (this.submitting()) return;
    this.submitting.set(true);
    this.actionError.set('');
    this.feedbackMsg.set('');

    this.data.cancelMyTrainerRequest(id).subscribe({
      next: () => {
        this.submitting.set(false);
        this.feedbackMsg.set('Trainer request cancelled.');
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.actionError.set(err.error?.detail ?? 'Could not cancel request.');
      }
    });
  }

  protected initialsFor(name: string): string {
    const trimmed = name.trim();
    if (!trimmed) return '?';
    const parts = trimmed.split(/\s+/);
    return (parts[0][0] + (parts[1]?.[0] ?? '')).toUpperCase();
  }

  protected formatDay(dayOfWeek: number | string): string {
    if (typeof dayOfWeek === 'number' && dayOfWeek >= 0 && dayOfWeek <= 6) {
      return DAY_NAMES[dayOfWeek];
    }
    return String(dayOfWeek);
  }

  private toIsoDate(d: Date): string {
    const y = d.getFullYear();
    const m = String(d.getMonth() + 1).padStart(2, '0');
    const day = String(d.getDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }
}
