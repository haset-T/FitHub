import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';

import { TrainerClientSummaryDto, TrainerService } from './trainer.service';

@Component({
  selector: 'app-trainer-clients',
  imports: [FormsModule],
  styleUrl: './trainer-shared.css',
  styles: [
    `
      :host {
        display: block;
        min-width: 0;
        max-width: 100%;
      }

      .clients-page {
        min-width: 0;
        max-width: 100%;
        overflow-x: hidden;
      }

      .clients-header {
        display: flex;
        flex-wrap: wrap;
        align-items: flex-end;
        justify-content: space-between;
        gap: 1rem;
        min-width: 0;
      }

      .search-wrap {
        width: 100%;
        max-width: 340px;
        min-width: 0;
        box-sizing: border-box;
      }

      .search-wrap .search-input {
        width: 100%;
        box-sizing: border-box;
      }

      .table-card {
        padding: 0;
        overflow: hidden;
        min-width: 0;
      }

      .clients-table {
        width: 100%;
        border-collapse: collapse;
        table-layout: auto;
      }

      .clients-table thead th {
        text-align: left;
        padding: 0.75rem 1rem;
        font-size: 0.78rem;
        font-weight: 600;
        text-transform: uppercase;
        letter-spacing: 0.04em;
        opacity: 0.72;
        border-bottom: 1px solid var(--border-color, rgba(148, 163, 184, 0.25));
      }

      .clients-row {
        cursor: pointer;
        border-bottom: 1px solid var(--border-color, rgba(148, 163, 184, 0.18));
        transition: background 0.12s ease;
      }

      .clients-row:last-child {
        border-bottom: none;
      }

      .clients-row:hover,
      .clients-row:focus-visible {
        background: rgba(37, 99, 235, 0.06);
        outline: none;
      }

      .clients-row:focus-visible {
        box-shadow: inset 0 0 0 2px var(--accent, #2563eb);
      }

      .clients-row td {
        padding: 0.85rem 1rem;
        vertical-align: middle;
        font-size: 0.9rem;
      }

      .name-cell {
        display: flex;
        align-items: center;
        gap: 0.65rem;
        min-width: 0;
      }

      .name-cell strong {
        white-space: nowrap;
        overflow: hidden;
        text-overflow: ellipsis;
      }

      .cell-sub {
        display: block;
        font-size: 0.78rem;
        opacity: 0.72;
      }

      @media (max-width: 820px) {
        .clients-table thead {
          display: none;
        }

        .clients-table,
        .clients-table tbody,
        .clients-row,
        .clients-row td {
          display: block;
          width: 100%;
          box-sizing: border-box;
        }

        .clients-row {
          padding: 0.85rem 1rem;
        }

        .clients-row td {
          display: flex;
          justify-content: space-between;
          align-items: center;
          gap: 0.75rem;
          padding: 0.3rem 0;
          border: none;
        }

        .clients-row td::before {
          content: attr(data-label);
          font-size: 0.76rem;
          font-weight: 600;
          text-transform: uppercase;
          letter-spacing: 0.03em;
          opacity: 0.68;
          flex-shrink: 0;
        }

        .clients-row td.name-td {
          padding-bottom: 0.45rem;
        }

        .clients-row td.name-td::before {
          display: none;
        }
      }
    `
  ],
  template: `
    <div class="trainer-page clients-page">
      <header class="page-header clients-header">
        <div>
          <h1 class="page-title">My Clients</h1>
          <p class="page-subtitle">Only clients currently assigned to you.</p>
        </div>
        <div class="search-wrap">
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
      } @else if (visibleClients().length === 0) {
        <div class="surface-card state-card">
          <h2 style="margin: 0 0 0.35rem;">No clients match</h2>
          <p class="client-meta" style="margin: 0;">
            @if (search().trim()) {
              Try adjusting your search.
            } @else {
              You don't have any assigned clients yet.
            }
          </p>
        </div>
      } @else {
        <section class="surface-card table-card" aria-label="Assigned clients">
          <table class="clients-table">
            <thead>
              <tr>
                <th>Name</th>
                <th>Phone</th>
                <th>Membership</th>
                <th>Trainer period ends</th>
                <th>Membership days left</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              @for (client of visibleClients(); track client.customerRecordId) {
                <tr
                  class="clients-row"
                  tabindex="0"
                  role="link"
                  [attr.aria-label]="'Open details for ' + client.fullName"
                  (click)="openClient(client)"
                  (keydown.enter)="openClient(client)"
                  (keydown.space)="openClientFromSpace($event, client)"
                >
                  <td class="name-td" data-label="Name">
                    <div class="name-cell">
                      <span class="avatar-circle" aria-hidden="true">{{ initials(client.fullName) }}</span>
                      <strong>{{ client.fullName }}</strong>
                    </div>
                  </td>
                  <td data-label="Phone">{{ client.phone }}</td>
                  <td data-label="Membership">{{ client.membershipStatus }}</td>
                  <td data-label="Trainer period ends">
                    @if (client.trainerPeriodEndDate) {
                      <span>{{ client.trainerPeriodEndDate }}</span>
                      @if (client.trainerDaysLeft !== null && client.trainerDaysLeft !== undefined) {
                        <span class="cell-sub">
                          {{ client.trainerDaysLeft === 0 ? 'Ends today' : client.trainerDaysLeft + 'd left' }}
                        </span>
                      }
                    } @else {
                      <span class="cell-sub">—</span>
                    }
                  </td>
                  <td data-label="Membership days left">
                    @if (client.daysLeft !== null && client.daysLeft >= 0) {
                      {{ client.daysLeft }}d left
                    } @else {
                      Ended
                    }
                  </td>
                  <td data-label="Status">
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
                    </div>
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </section>
      }
    </div>
  `
})
export class TrainerClients implements OnInit {
  private readonly trainerService = inject(TrainerService);
  private readonly router = inject(Router);

  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly search = signal('');
  protected readonly clients = signal<TrainerClientSummaryDto[]>([]);

  protected readonly visibleClients = computed(() =>
    [...this.clients()].sort((a, b) => {
      const aNeeds = a.radarStatus === 'NeedsAttention' ? 0 : 1;
      const bNeeds = b.radarStatus === 'NeedsAttention' ? 0 : 1;
      if (aNeeds !== bNeeds) {
        return aNeeds - bNeeds;
      }
      return a.fullName.localeCompare(b.fullName, undefined, { sensitivity: 'base' });
    })
  );

  ngOnInit() {
    this.loadClients();
  }

  protected onSearch(value: string) {
    this.search.set(value);
    this.loadClients();
  }

  protected openClient(client: TrainerClientSummaryDto) {
    this.router.navigate(['/trainer/clients', client.customerRecordId]);
  }

  protected openClientFromSpace(event: Event, client: TrainerClientSummaryDto) {
    event.preventDefault();
    this.openClient(client);
  }

  protected initials(fullName: string): string {
    const parts = fullName.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) {
      return 'C';
    }
    if (parts.length === 1) {
      return parts[0].slice(0, 2).toUpperCase();
    }
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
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
