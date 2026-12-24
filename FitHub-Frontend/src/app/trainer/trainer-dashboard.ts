import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { TrainerClientSummaryDto, TrainerDashboardDto, TrainerService } from './trainer.service';

@Component({
  selector: 'app-trainer-dashboard',
  imports: [RouterLink, DatePipe],
  styleUrl: './trainer-shared.css',
  template: `
    <div class="trainer-page">
      <header class="page-header">
        <div>
          <h1 class="page-title">Welcome back, {{ auth.user()?.userName || 'Coach' }}</h1>
          <p class="page-subtitle">Here is your coaching snapshot for today.</p>
        </div>
        <div style="display: flex; flex-wrap: wrap; align-items: center; gap: 0.75rem;">
          <div class="date-box" aria-label="Today's date">{{ todayLabel }}</div>
          <a class="btn btn-primary" routerLink="/trainer/radar">Open Radar</a>
        </div>
      </header>

      @if (loading()) {
        <div class="kpi-grid">
          <div class="skeleton"></div>
          <div class="skeleton"></div>
          <div class="skeleton"></div>
          <div class="skeleton"></div>
          <div class="skeleton"></div>
        </div>
      } @else if (error()) {
        <div class="alert-banner" role="alert">{{ error() }}</div>
      } @else if (dashboard()) {
        <section class="kpi-grid" aria-label="Coaching metrics">
          <a class="surface-card kpi-card" routerLink="/trainer/clients">
            <div class="stat-top">
              <span class="stat-icon" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2">
                  <path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" />
                  <circle cx="9" cy="7" r="4" />
                  <path d="M23 21v-2a4 4 0 0 0-3-3.87" />
                  <path d="M16 3.13a4 4 0 0 1 0 7.75" />
                </svg>
              </span>
              <span class="kpi-label">Assigned clients</span>
            </div>
            <span class="kpi-value">{{ dashboard()!.assignedClientCount }}</span>
            @if (dashboard()!.upcomingClientCount > 0) {
              <span class="client-meta" style="margin-top: 0.25rem;">
                +{{ dashboard()!.upcomingClientCount }} upcoming
              </span>
            }
          </a>

          <div class="surface-card kpi-card">
            <div class="stat-top">
              <span class="stat-icon" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2">
                  <path d="M9 11l3 3L22 4" />
                  <path d="M21 12v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h11" />
                </svg>
              </span>
              <span class="kpi-label">Checked in today</span>
            </div>
            <span class="kpi-value">{{ dashboard()!.checkedInTodayCount }}</span>
          </div>

          <a class="surface-card kpi-card" routerLink="/trainer/radar">
            <div class="stat-top">
              <span class="stat-icon" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2">
                  <circle cx="12" cy="12" r="10" />
                  <line x1="12" y1="8" x2="12" y2="12" />
                  <line x1="12" y1="16" x2="12.01" y2="16" />
                </svg>
              </span>
              <span class="kpi-label">Needs attention</span>
            </div>
            <span class="kpi-value">{{ dashboard()!.radarSummary.needsAttentionCount }}</span>
          </a>

          <a class="surface-card kpi-card" routerLink="/trainer/radar">
            <div class="stat-top">
              <span class="stat-icon" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2">
                  <circle cx="12" cy="12" r="10" />
                  <polyline points="12 6 12 12 16 14" />
                </svg>
              </span>
              <span class="kpi-label">Ending soon</span>
            </div>
            <span class="kpi-value">{{ dashboard()!.radarSummary.endingSoonCount }}</span>
          </a>

          <a class="surface-card kpi-card" routerLink="/trainer/radar">
            <div class="stat-top">
              <span class="stat-icon" aria-hidden="true">
                <svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2">
                  <line x1="12" y1="2" x2="12" y2="22" />
                  <line x1="2" y1="12" x2="22" y2="12" />
                  <line x1="4.93" y1="4.93" x2="19.07" y2="19.07" />
                  <line x1="19.07" y1="4.93" x2="4.93" y2="19.07" />
                </svg>
              </span>
              <span class="kpi-label">Frozen</span>
            </div>
            <span class="kpi-value">{{ dashboard()!.radarSummary.frozenCount }}</span>
          </a>
        </section>

        <section class="panels-grid" aria-label="Needs attention and today's check-ins">
          <article class="surface-card">
            <div class="panel-head">
              <h2>Needs attention</h2>
              <a class="btn" routerLink="/trainer/radar">View all</a>
            </div>
            @if (topRadar().length === 0) {
              <p class="client-meta" style="margin: 0;">Great job — no clients currently need urgent attention.</p>
            } @else {
              <div class="list-stack">
                @for (client of topRadar(); track client.customerRecordId) {
                  <a class="list-row" [routerLink]="['/trainer/clients', client.customerRecordId]" style="text-decoration: none; color: inherit;">
                    <div class="row-main">
                      <span class="avatar-circle" aria-hidden="true">{{ initials(client.fullName) }}</span>
                      <div>
                        <strong>{{ client.fullName }}</strong>
                        <div class="client-meta">{{ client.phone }}</div>
                      </div>
                    </div>
                    <div class="badge-row">
                      @if (client.radarStatus === 'NeedsAttention') {
                        <span class="status-badge attention">! Needs attention</span>
                      }
                      @if (client.endingSoon) {
                        <span class="status-badge ending">◷ Ending soon</span>
                      }
                      @if (client.contacted) {
                        <span class="status-badge contacted">✓ Contacted</span>
                      }
                    </div>
                  </a>
                }
              </div>
            }
          </article>

          <article class="surface-card">
            <div class="panel-head">
              <h2>Today's check-ins</h2>
              <a class="btn" routerLink="/trainer/clients">All clients</a>
            </div>
            @if (dashboard()!.checkedInToday.length === 0) {
              <p class="client-meta" style="margin: 0;">No assigned clients have checked in yet today.</p>
            } @else {
              <div class="list-stack">
                @for (item of dashboard()!.checkedInToday; track item.customerRecordId) {
                  <a class="list-row" [routerLink]="['/trainer/clients', item.customerRecordId]" style="text-decoration: none; color: inherit;">
                    <div class="row-main">
                      <span class="avatar-circle" aria-hidden="true">{{ initials(item.fullName) }}</span>
                      <strong>{{ item.fullName }}</strong>
                    </div>
                    <span class="client-meta">{{ item.checkedInAtUtc | date: 'shortTime' }}</span>
                  </a>
                }
              </div>
            }
          </article>
        </section>
      }
    </div>
  `
})
export class TrainerDashboard implements OnInit {
  protected readonly auth = inject(AuthService);
  private readonly trainerService = inject(TrainerService);
  private readonly router = inject(Router);

  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly dashboard = signal<TrainerDashboardDto | null>(null);
  protected readonly topRadar = signal<TrainerClientSummaryDto[]>([]);
  protected readonly todayLabel = new Intl.DateTimeFormat('en-US', {
    weekday: 'short',
    month: 'short',
    day: 'numeric',
    year: 'numeric'
  }).format(new Date());

  ngOnInit() {
    this.trainerService.getDashboard().subscribe({
      next: data => {
        this.dashboard.set(data);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        if (err.status === 403 && err.error?.code === 'MUST_CHANGE_PASSWORD') {
          this.router.navigate(['/trainer/profile'], { queryParams: { mustChange: '1' } });
          return;
        }
        this.error.set(err.error?.detail ?? "We couldn't load your dashboard.");
        this.loading.set(false);
      }
    });

    this.trainerService.getRadar().subscribe({
      next: radar => {
        this.topRadar.set([...radar.needsAttention, ...radar.endingSoon].slice(0, 5));
      }
    });
  }

  protected initials(name: string): string {
    return name
      .trim()
      .split(/\s+/)
      .slice(0, 2)
      .map(part => part.charAt(0).toUpperCase())
      .join('') || '?';
  }
}
