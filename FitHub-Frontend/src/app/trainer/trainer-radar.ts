import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { TrainerClientSummaryDto, TrainerRadarResponseDto, TrainerService } from './trainer.service';

type RadarTab = 'needsAttention' | 'endingSoon' | 'frozen' | 'onTrack';

@Component({
  selector: 'app-trainer-radar',
  imports: [RouterLink],
  styleUrl: './trainer-shared.css',
  template: `
    <div class="trainer-page">
      <header class="page-header">
        <div>
          <h1 class="page-title">Needs Attention Radar</h1>
          <p class="page-subtitle">Active memberships only. Frozen clients are never counted as missing.</p>
        </div>
      </header>

      @if (loading()) {
        <div class="client-grid">
          <div class="skeleton"></div>
          <div class="skeleton"></div>
          <div class="skeleton"></div>
        </div>
      } @else if (error()) {
        <div class="alert-banner" role="alert">{{ error() }}</div>
      } @else if (radar()) {
        <div class="tab-row" role="tablist" aria-label="Radar categories">
          <button type="button" class="tab-btn" role="tab" [class.active]="tab() === 'needsAttention'" [attr.aria-selected]="tab() === 'needsAttention'" (click)="tab.set('needsAttention')">
            ! Needs Attention ({{ radar()!.summary.needsAttentionCount }})
          </button>
          <button type="button" class="tab-btn" role="tab" [class.active]="tab() === 'endingSoon'" [attr.aria-selected]="tab() === 'endingSoon'" (click)="tab.set('endingSoon')">
            ◷ Ending Soon ({{ radar()!.summary.endingSoonCount }})
          </button>
          <button type="button" class="tab-btn" role="tab" [class.active]="tab() === 'frozen'" [attr.aria-selected]="tab() === 'frozen'" (click)="tab.set('frozen')">
            ❄ Frozen ({{ radar()!.summary.frozenCount }})
          </button>
          <button type="button" class="tab-btn" role="tab" [class.active]="tab() === 'onTrack'" [attr.aria-selected]="tab() === 'onTrack'" (click)="tab.set('onTrack')">
            ✓ On Track ({{ radar()!.summary.onTrackCount }})
          </button>
        </div>

        @if (activeItems().length === 0) {
          <div class="surface-card state-card">
            <h2 style="margin: 0 0 0.35rem;">Nothing here</h2>
            <p class="client-meta" style="margin: 0;">No clients are currently in this radar category.</p>
          </div>
        } @else {
          <div class="client-grid">
            @for (client of activeItems(); track client.customerRecordId) {
              <a class="surface-card client-card" [routerLink]="['/trainer/clients', client.customerRecordId]">
                <div class="client-card-top">
                  <div>
                    <h2 class="client-name">{{ client.fullName }}</h2>
                    <div class="client-meta">{{ client.phone }}</div>
                  </div>
                  @if (tab() === 'frozen' && client.frozenReturnDate) {
                    <span class="client-meta">Returns {{ client.frozenReturnDate }}</span>
                  } @else if (client.daysLeft !== null) {
                    <span class="client-meta">{{ client.daysLeft }}d left</span>
                  }
                </div>

                @if (tab() === 'needsAttention' && client.daysSinceLastCheckIn !== null) {
                  <div class="client-meta">{{ client.daysSinceLastCheckIn }} days since last check-in</div>
                }

                <div class="badge-row">
                  @if (client.radarStatus === 'NeedsAttention') {
                    <span class="status-badge attention">! Needs attention</span>
                  } @else if (client.radarStatus === 'Frozen') {
                    <span class="status-badge frozen">❄ Frozen</span>
                  } @else if (client.radarStatus === 'EndingSoon') {
                    <span class="status-badge ending">◷ Ending soon</span>
                  } @else {
                    <span class="status-badge ontrack">✓ On track</span>
                  }

                  @if (client.radarStatus === 'NeedsAttention' && client.endingSoon) {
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
      }
    </div>
  `
})
export class TrainerRadar implements OnInit {
  private readonly trainerService = inject(TrainerService);

  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly tab = signal<RadarTab>('needsAttention');
  protected readonly radar = signal<TrainerRadarResponseDto | null>(null);

  protected readonly activeItems = computed<TrainerClientSummaryDto[]>(() => {
    const data = this.radar();
    if (!data) {
      return [];
    }
    return data[this.tab()];
  });

  ngOnInit() {
    this.trainerService.getRadar().subscribe({
      next: data => {
        this.radar.set(data);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.error.set(err.error?.detail ?? "We couldn't load the radar.");
        this.loading.set(false);
      }
    });
  }
}
