import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';

import { TrainerClientSummaryDto, TrainerService } from './trainer.service';

@Component({
  selector: 'app-trainer-clients',
  imports: [RouterLink, FormsModule],
  styleUrl: './trainer-shared.css',
  template: `
    <div class="trainer-page">
      <header class="page-header">
        <div>
          <h1 class="page-title">My Clients</h1>
          <p class="page-subtitle">Only clients currently assigned to you.</p>
        </div>
        <div style="min-width: 240px; flex: 1; max-width: 340px;">
          <input
            class="search-input"
            type="search"
            placeholder="Search by name or phone..."
            aria-label="Search clients"
            [ngModel]="search()"
            (ngModelChange)="onSearch($event)"
          />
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
      } @else if (clients().length === 0) {
        <div class="surface-card state-card">
          <h2 style="margin: 0 0 0.35rem;">No clients found</h2>
          <p class="client-meta" style="margin: 0;">Try clearing your search or check back once clients are assigned.</p>
        </div>
      } @else {
        <div class="client-grid">
          @for (client of clients(); track client.customerRecordId) {
            <a class="surface-card client-card" [routerLink]="['/trainer/clients', client.customerRecordId]">
              <div class="client-card-top">
                <div>
                  <h2 class="client-name">{{ client.fullName }}</h2>
                  <div class="client-meta">{{ client.phone }}</div>
                </div>
                <span class="client-meta">
                  @if (client.daysLeft !== null && client.daysLeft >= 0) {
                    {{ client.daysLeft }}d left
                  } @else {
                    Ended
                  }
                </span>
              </div>

              <div class="client-meta">Membership: <strong>{{ client.membershipStatus }}</strong></div>

              <div class="badge-row">
                @if (client.radarStatus === 'NeedsAttention') {
                  <span class="status-badge attention">! Needs attention</span>
                } @else if (client.radarStatus === 'Frozen') {
                  <span class="status-badge frozen">❄ Frozen</span>
                } @else if (client.radarStatus === 'EndingSoon') {
                  <span class="status-badge ending">◷ Ending soon</span>
                } @else if (client.radarStatus === 'OnTrack') {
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
    </div>
  `
})
export class TrainerClients implements OnInit {
  private readonly trainerService = inject(TrainerService);

  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly search = signal('');
  protected readonly clients = signal<TrainerClientSummaryDto[]>([]);

  ngOnInit() {
    this.loadClients();
  }

  onSearch(value: string) {
    this.search.set(value);
    this.loadClients();
  }

  private loadClients() {
    this.loading.set(true);
    this.error.set('');
    this.trainerService.getClients(this.search()).subscribe({
      next: data => {
        this.clients.set(data);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.error.set(err.error?.detail ?? "We couldn't load your clients.");
        this.loading.set(false);
      }
    });
  }
}
