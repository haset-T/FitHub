import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';
import { catchError, forkJoin, of } from 'rxjs';

import { FreezeMembershipInfo } from '../receptionist/membership-freeze.service';
import { CustomerDataService, MyMembership } from './customer-data.service';

@Component({
  selector: 'app-customer-membership',
  imports: [RouterLink, TranslatePipe, DatePipe, FormsModule],
  template: `
    <div class="page-head reveal" style="--i: 0">
      <div>
        <h1>{{ 'customer.membership.title' | translate }}</h1>
        <p>{{ 'customer.membership.subtitle' | translate }}</p>
      </div>
      <a routerLink="/customer/buy" class="primary-action">
        {{ 'customer.membership.browsePackages' | translate }} &rarr;
      </a>
    </div>

    @if (loading()) {
      <div class="customer-card skeleton-card" aria-busy="true">
        <div class="skeleton sk-line w-40"></div>
        <div class="skeleton sk-big"></div>
        <div class="skeleton sk-line w-70"></div>
      </div>
    } @else if (loadError()) {
      <div class="customer-card error-card" role="alert">
        <p>{{ 'customer.membership.loadError' | translate }}</p>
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

      @if (!activeMembership() && upcomingMemberships().length === 0 && pastMemberships().length === 0) {
        <div class="customer-card empty-card reveal" style="--i: 1">
          <h2>{{ 'customer.membership.emptyTitle' | translate }}</h2>
          <p>{{ 'customer.membership.emptyDesc' | translate }}</p>
          <a routerLink="/packages" class="primary-action">
            {{ 'customer.membership.browsePackages' | translate }} &rarr;
          </a>
        </div>
      } @else {
        <!-- Current Membership -->
        @if (activeMembership(); as current) {
          <section class="customer-card plan-card reveal" style="--i: 1">
            <div class="card-head">
              <h2>{{ 'customer.membership.currentTitle' | translate }}</h2>
              <span class="badge" [class.frozen]="freeze()?.isFrozen">
                @if (freeze()?.isFrozen) {
                  {{ 'customer.home.statusFrozen' | translate }}
                } @else {
                  {{ 'customer.home.statusActive' | translate }}
                }
              </span>
            </div>
            <h3>{{ current.packageName }}</h3>
            <div class="meta-row">
              <span>{{ 'customer.home.startDate' | translate }}: <strong>{{ current.startDate | date: 'MMM d, y' }}</strong></span>
              <span>{{ 'customer.home.endDate' | translate }}: <strong>{{ current.endDate | date: 'MMM d, y' }}</strong></span>
              @if (current.daysLeft !== null) {
                <span><strong>{{ current.daysLeft }}</strong> {{ (current.daysLeft === 1 ? 'customer.home.dayLeft' : 'customer.home.daysLeft') | translate }}</span>
              }
            </div>
          </section>
        }

        <!-- Freeze Controls -->
        @if (freeze(); as f) {
          <section class="customer-card freeze-card reveal" style="--i: 2">
            <div class="card-head">
              <h2>{{ 'customer.membership.freezeTitle' | translate }}</h2>
              <span class="allowance">
                {{ 'customer.membership.freezeAllowance' | translate: { remaining: f.freezeDaysRemaining, allowed: f.freezeDaysAllowed } }}
              </span>
            </div>
            <p class="sub-meta">
              {{ 'customer.membership.freezesUsed' | translate: { used: f.freezesUsedCount, max: f.maxFreezeCount } }}
            </p>

            @if (f.isFrozen && f.activeFreeze; as activeF) {
              <div class="frozen-box">
                <p>
                  {{
                    'customer.membership.frozenBanner'
                      | translate: { date: (activeF.endDate | date: 'MMM d, y'), days: activeF.plannedDays }
                  }}
                </p>
                <div class="btn-row">
                  <button type="button" class="primary-btn" [disabled]="submitting()" (click)="unfreeze()">
                    {{ 'customer.membership.unfreezeBtn' | translate }}
                  </button>
                  <button type="button" class="ghost-btn" [disabled]="submitting()" (click)="cancelFreeze(activeF.id)">
                    {{ 'customer.membership.cancelFreezeBtn' | translate }}
                  </button>
                </div>
              </div>
            } @else if (f.canFreeze) {
              <div class="freeze-form">
                <div class="field-row">
                  <label>
                    <span>{{ 'customer.membership.freezeDaysLabel' | translate }}</span>
                    <input
                      type="number"
                      [min]="f.minFreezeDays"
                      [max]="f.freezeDaysRemaining"
                      [(ngModel)]="freezeDays"
                      [disabled]="submitting()"
                    />
                  </label>
                  <label class="grow">
                    <span>{{ 'customer.membership.freezeReasonLabel' | translate }}</span>
                    <input
                      type="text"
                      maxlength="200"
                      [(ngModel)]="freezeReason"
                      [placeholder]="'customer.membership.freezeReasonPlaceholder' | translate"
                      [disabled]="submitting()"
                    />
                  </label>
                </div>

                @if (previewEndDate(); as newEnd) {
                  <p class="preview-note">
                    {{ 'customer.membership.newEndDate' | translate: { date: (newEnd | date: 'MMM d, y') } }}
                  </p>
                }

                @if (!confirmingFreeze()) {
                  <button
                    type="button"
                    class="primary-btn"
                    [disabled]="submitting() || !isFreezeDaysValid(f)"
                    (click)="confirmingFreeze.set(true)"
                  >
                    {{ 'customer.membership.freezeBtn' | translate }}
                  </button>
                } @else {
                  <div class="confirm-box">
                    <span>{{ 'customer.membership.confirmFreezeTitle' | translate }} ({{ freezeDays }} days)</span>
                    <div class="btn-row">
                      <button type="button" class="primary-btn" [disabled]="submitting()" (click)="submitFreeze()">
                        {{ 'customer.membership.confirmFreezeBtn' | translate }}
                      </button>
                      <button type="button" class="ghost-btn" [disabled]="submitting()" (click)="confirmingFreeze.set(false)">
                        {{ 'customer.membership.cancelBtn' | translate }}
                      </button>
                    </div>
                  </div>
                }
              </div>
            } @else if (f.cannotFreezeReason) {
              <p class="sub-meta">{{ f.cannotFreezeReason }}</p>
            }

            @if (f.history.length > 0) {
              <div class="history-wrap">
                <h3>{{ 'customer.membership.freezeHistory' | translate }}</h3>
                <ul class="history-list">
                  @for (h of f.history; track h.id) {
                    <li>
                      <div>
                        <strong>{{ h.startDate | date: 'MMM d, y' }} &rarr; {{ h.endDate | date: 'MMM d, y' }}</strong>
                        @if (h.reason) {
                          <span class="reason">{{ h.reason }}</span>
                        }
                      </div>
                      <span class="history-days">
                        {{ h.actualDaysUsed ?? h.plannedDays }}d
                        @if (h.isActive) {
                          <em>{{ 'customer.membership.activeTag' | translate }}</em>
                        }
                      </span>
                    </li>
                  }
                </ul>
              </div>
            }
          </section>
        }

        <!-- Upcoming -->
        @if (upcomingMemberships().length > 0) {
          <section class="customer-card reveal" style="--i: 3">
            <h2>{{ 'customer.membership.upcomingTitle' | translate }}</h2>
            <ul class="plan-list">
              @for (m of upcomingMemberships(); track m.id) {
                <li>
                  <div>
                    <strong>{{ m.packageName }}</strong>
                    <span>{{ m.startDate | date: 'MMM d, y' }} &rarr; {{ m.endDate | date: 'MMM d, y' }}</span>
                  </div>
                  <span class="badge">{{ 'customer.home.statusUpcoming' | translate }}</span>
                </li>
              }
            </ul>
          </section>
        }

        <!-- Past -->
        @if (pastMemberships().length > 0) {
          <section class="customer-card reveal" style="--i: 4">
            <h2>{{ 'customer.membership.pastTitle' | translate }}</h2>
            <ul class="plan-list">
              @for (m of pastMemberships(); track m.id) {
                <li>
                  <div>
                    <strong>{{ m.packageName }}</strong>
                    <span>{{ m.startDate | date: 'MMM d, y' }} &rarr; {{ m.endDate | date: 'MMM d, y' }}</span>
                  </div>
                  <span class="badge muted">{{ m.status }}</span>
                </li>
              }
            </ul>
          </section>
        }
      }
    }
  `,
  styles: `
    .page-head { display: flex; flex-wrap: wrap; gap: 12px; align-items: flex-start; justify-content: space-between; margin-bottom: 18px; }
    .page-head h1 { margin: 0 0 6px; font-size: clamp(1.5rem, 3vw, 2rem); font-weight: 800; color: var(--c-text); }
    .page-head p { margin: 0; color: var(--c-muted); font-size: 0.95rem; }
    .primary-action, .primary-btn {
      display: inline-flex; align-items: center; justify-content: center; gap: 8px;
      padding: 10px 16px; border-radius: 12px; border: 1px solid var(--c-accent);
      background: var(--c-accent); color: var(--c-accent-contrast);
      font-weight: 700; text-decoration: none; cursor: pointer;
    }
    .primary-btn:disabled, .ghost-btn:disabled { opacity: 0.55; cursor: not-allowed; }
    .ghost-btn {
      padding: 10px 14px; border-radius: 12px; border: 1px solid var(--c-border);
      background: transparent; color: var(--c-text); font-weight: 700; cursor: pointer;
    }
    .customer-card { margin-bottom: 16px; }
    .card-head { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 10px; margin-bottom: 10px; }
    h2 { margin: 0 0 8px; font-size: 1.05rem; font-weight: 800; color: var(--c-text); }
    h3 { margin: 0 0 10px; font-size: 1.25rem; font-weight: 800; color: var(--c-text); }
    .badge { padding: 3px 10px; border-radius: 999px; font-size: 0.74rem; font-weight: 800; background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); }
    .badge.frozen { background: rgba(56, 189, 248, 0.16); color: #38bdf8; }
    .badge.muted { background: rgba(148, 163, 184, 0.16); color: var(--c-muted); }
    .allowance { font-size: 0.85rem; font-weight: 700; color: var(--c-accent); }
    .sub-meta { margin: 0 0 14px; font-size: 0.88rem; color: var(--c-muted); }
    .meta-row { display: flex; flex-wrap: wrap; gap: 18px; font-size: 0.9rem; color: var(--c-muted); }
    .meta-row strong { color: var(--c-text); }
    .freeze-form { display: flex; flex-direction: column; gap: 12px; }
    .field-row { display: flex; flex-wrap: wrap; gap: 12px; }
    label { display: flex; flex-direction: column; gap: 6px; font-size: 0.84rem; font-weight: 600; color: var(--c-muted); }
    label.grow { flex: 1; min-width: 180px; }
    input { padding: 10px 12px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-bg); color: var(--c-text); }
    .preview-note { margin: 0; font-size: 0.88rem; font-weight: 700; color: var(--c-accent); }
    .confirm-box, .frozen-box { display: flex; flex-direction: column; gap: 10px; padding: 14px; border-radius: 12px; background: var(--c-accent-soft); border: 1px solid var(--c-border); }
    .frozen-box p { margin: 0; font-weight: 600; }
    .btn-row { display: flex; flex-wrap: wrap; gap: 10px; }
    .history-wrap { margin-top: 18px; padding-top: 14px; border-top: 1px solid var(--c-border); }
    .history-wrap h3 { font-size: 0.95rem; }
    .history-list, .plan-list { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 10px; }
    .history-list li, .plan-list li { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 8px; padding: 12px; border-radius: 12px; border: 1px solid var(--c-border); }
    .history-list strong, .plan-list strong { display: block; color: var(--c-text); }
    .history-list .reason, .plan-list span { font-size: 0.84rem; color: var(--c-muted); }
    .history-days { font-weight: 700; color: var(--c-accent); display: inline-flex; gap: 8px; align-items: center; }
    .history-days em { font-style: normal; font-size: 0.72rem; padding: 2px 7px; border-radius: 999px; background: var(--c-accent-soft); }
    .banner { padding: 12px 14px; border-radius: 12px; margin-bottom: 14px; font-weight: 600; font-size: 0.9rem; }
    .banner.success { background: var(--c-accent-soft); color: var(--c-accent); border: 1px solid var(--c-border); }
    .banner.error { background: rgba(239, 68, 68, 0.14); color: var(--c-danger); border: 1px solid rgba(239, 68, 68, 0.3); }
    .empty-card { text-align: center; padding: 36px 20px; display: flex; flex-direction: column; align-items: center; gap: 10px; }
    .empty-card p { margin: 0 0 8px; color: var(--c-muted); }
    .error-card { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 12px; }
    .error-card p { margin: 0; color: var(--c-danger); font-weight: 600; }
    .retry-btn { padding: 8px 14px; border-radius: 10px; border: 1px solid var(--c-border); background: var(--c-accent-soft); color: var(--c-accent); font-weight: 700; cursor: pointer; }
    .skeleton-card { display: flex; flex-direction: column; gap: 12px; }
    .skeleton { border-radius: 10px; background: var(--c-card-hover); height: 14px; }
    .sk-big { height: 56px; }
    .w-40 { width: 40%; }
    .w-70 { width: 70%; }
    .reveal { animation: fadeUp 0.4s ease both; animation-delay: calc(var(--i, 0) * 60ms); }
    @keyframes fadeUp { from { opacity: 0; transform: translateY(10px); } to { opacity: 1; transform: translateY(0); } }
    @media (prefers-reduced-motion: reduce) { .reveal { animation: none; } }
  `
})
export class CustomerMembership implements OnInit {
  private readonly data = inject(CustomerDataService);
  private readonly translate = inject(TranslateService);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly submitting = signal(false);
  protected readonly confirmingFreeze = signal(false);
  protected readonly feedbackMsg = signal('');
  protected readonly actionError = signal('');

  protected readonly memberships = signal<MyMembership[]>([]);
  protected readonly freeze = signal<FreezeMembershipInfo | null>(null);

  protected freezeDays = 3;
  protected freezeReason = '';

  protected readonly activeMembership = computed(
    () => this.memberships().find(m => m.daysLeft !== null && m.daysLeft >= 0 && m.daysUntilStart === null) ?? null
  );
  protected readonly upcomingMemberships = computed(() =>
    this.memberships().filter(m => m.daysUntilStart !== null && m.daysUntilStart > 0)
  );
  protected readonly pastMemberships = computed(() =>
    this.memberships().filter(m => m.daysLeft === null && m.daysUntilStart === null)
  );

  protected readonly previewEndDate = computed<string | null>(() => {
    const end = this.activeMembership()?.endDate;
    if (!end || !this.freezeDays || this.freezeDays <= 0) return null;
    const d = new Date(end + 'T00:00:00Z');
    d.setUTCDate(d.getUTCDate() + Math.floor(this.freezeDays));
    return d.toISOString().slice(0, 10);
  });

  ngOnInit() {
    this.load();
  }

  protected load() {
    this.loading.set(true);
    this.loadError.set(false);
    forkJoin({
      memberships: this.data.getMyMemberships(),
      freeze: this.data.getMyFreeze().pipe(catchError(() => of(null)))
    }).subscribe({
      next: ({ memberships, freeze }) => {
        this.memberships.set(memberships ?? []);
        this.freeze.set(freeze);
        if (freeze && freeze.minFreezeDays > 0) {
          this.freezeDays = freeze.minFreezeDays;
        }
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }

  protected isFreezeDaysValid(f: FreezeMembershipInfo): boolean {
    const days = Number(this.freezeDays);
    return Number.isInteger(days) && days >= f.minFreezeDays && days <= f.freezeDaysRemaining;
  }

  protected submitFreeze() {
    if (this.submitting()) return;
    this.submitting.set(true);
    this.feedbackMsg.set('');
    this.actionError.set('');

    this.data
      .freezeMyMembership({
        days: Number(this.freezeDays),
        reason: this.freezeReason.trim() || null
      })
      .subscribe({
        next: info => {
          this.freeze.set(info);
          this.freezeReason = '';
          this.confirmingFreeze.set(false);
          this.submitting.set(false);
          this.feedbackMsg.set(this.translate.instant('customer.membership.frozenSuccess'));
          this.load();
        },
        error: (err: HttpErrorResponse) => {
          this.submitting.set(false);
          this.confirmingFreeze.set(false);
          this.actionError.set(err.error?.detail ?? 'Could not freeze your membership.');
        }
      });
  }

  protected unfreeze() {
    if (this.submitting()) return;
    this.submitting.set(true);
    this.feedbackMsg.set('');
    this.actionError.set('');

    this.data.unfreezeMyMembership().subscribe({
      next: info => {
        this.freeze.set(info);
        this.submitting.set(false);
        this.feedbackMsg.set(this.translate.instant('customer.membership.unfrozenSuccess'));
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.actionError.set(err.error?.detail ?? 'Could not unfreeze your membership.');
      }
    });
  }

  protected cancelFreeze(freezeId: number) {
    if (this.submitting()) return;
    this.submitting.set(true);
    this.feedbackMsg.set('');
    this.actionError.set('');

    this.data.cancelMyFreeze(freezeId).subscribe({
      next: info => {
        this.freeze.set(info);
        this.submitting.set(false);
        this.feedbackMsg.set(this.translate.instant('customer.membership.cancelledSuccess'));
        this.load();
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.actionError.set(err.error?.detail ?? 'Could not cancel the freeze.');
      }
    });
  }
}
