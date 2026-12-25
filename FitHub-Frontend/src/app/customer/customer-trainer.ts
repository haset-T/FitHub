import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { TranslatePipe } from '@ngx-translate/core';

import { CustomerDataService, MyTrainer } from './customer-data.service';

const DAY_NAMES = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];

@Component({
  selector: 'app-customer-trainer',
  imports: [TranslatePipe, DatePipe],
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
    } @else if (!trainer()) {
      <div class="customer-card empty-card reveal" style="--i: 1">
        <h2>{{ 'customer.trainer.emptyTitle' | translate }}</h2>
        <p>{{ 'customer.trainer.emptyDesc' | translate }}</p>
      </div>
    } @else if (trainer(); as t) {
      <section class="customer-card trainer-hero reveal" style="--i: 1">
        <div class="profile-row">
          @if (t.photoUrl) {
            <img class="photo" [src]="t.photoUrl" [alt]="t.fullName" />
          } @else {
            <span class="avatar" aria-hidden="true">{{ initials() }}</span>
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
    .shift-list strong { color: var(--c-text); }
    .shift-list span { color: var(--c-muted); font-size: 0.86rem; font-weight: 600; }
    .muted { margin: 0; color: var(--c-muted); }
    .empty-card { text-align: center; padding: 36px 20px; }
    .empty-card h2 { margin: 0 0 6px; color: var(--c-text); }
    .empty-card p { margin: 0; color: var(--c-muted); }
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

  protected readonly initials = computed(() => {
    const name = this.trainer()?.fullName?.trim() ?? '';
    if (!name) return '?';
    const parts = name.split(/\s+/);
    return (parts[0][0] + (parts[1]?.[0] ?? '')).toUpperCase();
  });

  ngOnInit() {
    this.load();
  }

  protected load() {
    this.loading.set(true);
    this.loadError.set(false);
    this.data.getMyTrainer().subscribe({
      next: trainer => {
        this.trainer.set(trainer);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }

  protected formatDay(dayOfWeek: number | string): string {
    if (typeof dayOfWeek === 'number' && dayOfWeek >= 0 && dayOfWeek <= 6) {
      return DAY_NAMES[dayOfWeek];
    }
    return String(dayOfWeek);
  }
}
