import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';

import { TrainerClientDetailDto, TrainerService } from './trainer.service';

@Component({
  selector: 'app-trainer-client-detail',
  imports: [RouterLink, DatePipe, FormsModule],
  styleUrl: './trainer-shared.css',
  styles: [
    `
      .summary-grid {
        display: grid;
        grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
        gap: 0.9rem;
        margin-bottom: 1.25rem;
      }

      .summary-item {
        padding: 0.85rem 1rem;
        border-radius: 0.75rem;
        border: 1px solid var(--border-color, rgba(148, 163, 184, 0.22));
        background: var(--surface-card, transparent);
      }

      .summary-label {
        font-size: 0.76rem;
        font-weight: 600;
        text-transform: uppercase;
        letter-spacing: 0.04em;
        opacity: 0.68;
        margin-bottom: 0.25rem;
      }

      .summary-value {
        font-size: 0.98rem;
        font-weight: 600;
      }

      .summary-sub {
        font-size: 0.8rem;
        opacity: 0.75;
        margin-top: 0.15rem;
      }
    `
  ],
  template: `
    <div class="trainer-page">
      <div style="margin-bottom: 1rem;">
        <a class="btn" routerLink="/trainer/clients">← Back to My Clients</a>
      </div>

      @if (loading()) {
        <div class="skeleton" style="margin-bottom: 1rem;"></div>
        <div class="skeleton"></div>
      } @else if (error()) {
        <div class="alert-banner" role="alert">{{ error() }}</div>
      } @else if (detail()) {
        <header class="page-header surface-card">
          <div>
            <h1 class="page-title">{{ detail()!.client.fullName }}</h1>
            <p class="page-subtitle">
              {{ detail()!.client.phone }} · Assigned since {{ detail()!.assignedStartDate }}
            </p>
            <div class="badge-row" style="margin-top: 0.75rem;">
              @if (detail()!.client.radarStatus === 'NeedsAttention') {
                <span class="status-badge attention">! Needs attention</span>
              } @else if (detail()!.client.radarStatus === 'Frozen') {
                <span class="status-badge frozen">❄ Frozen</span>
              } @else if (detail()!.client.radarStatus === 'EndingSoon') {
                <span class="status-badge ending">◷ Ending soon</span>
              } @else if (detail()!.client.radarStatus === 'OnTrack') {
                <span class="status-badge ontrack">✓ On track</span>
              }
            </div>
          </div>
          @if (detail()!.client.radarStatus === 'NeedsAttention') {
            <button type="button" class="btn btn-primary" (click)="openFollowUpModal()">
              I followed up
            </button>
          }
        </header>

        @if (successMessage()) {
          <div class="alert-banner success" role="status">{{ successMessage() }}</div>
        }

        <section class="summary-grid" aria-label="Client summary">
          <div class="summary-item">
            <div class="summary-label">Trainer period</div>
            <div class="summary-value">
              {{ detail()!.assignedStartDate }}
              @if (detail()!.client.trainerPeriodEndDate) {
                – {{ detail()!.client.trainerPeriodEndDate }}
              }
            </div>
            @if (detail()!.client.trainerDaysLeft !== null && detail()!.client.trainerDaysLeft !== undefined) {
              <div class="summary-sub">
                {{ detail()!.client.trainerDaysLeft === 0 ? 'Ends today' : detail()!.client.trainerDaysLeft + ' days left' }}
              </div>
            }
          </div>

          <div class="summary-item">
            <div class="summary-label">Membership</div>
            <div class="summary-value">{{ detail()!.client.membershipStatus }}</div>
            <div class="summary-sub">
              @if (detail()!.client.membershipEndDate) {
                Ends {{ detail()!.client.membershipEndDate }}
              } @else {
                No active end date
              }
            </div>
          </div>

          <div class="summary-item">
            <div class="summary-label">Last check-in</div>
            <div class="summary-value">
              {{ detail()!.client.lastCheckInDate || 'None yet' }}
            </div>
          </div>

          @if (detail()!.client.radarStatus === 'Frozen') {
            <div class="summary-item">
              <div class="summary-label">Freeze period</div>
              <div class="summary-value">
                {{ detail()!.client.frozenStartDate || '—' }} – {{ detail()!.client.frozenReturnDate || '—' }}
              </div>
              <div class="summary-sub">Returns {{ detail()!.client.frozenReturnDate || '—' }}</div>
            </div>
          }
        </section>

        <section class="surface-card" style="margin-bottom: 1.25rem;">
          <h2 style="margin: 0 0 0.75rem; font-size: 1.15rem;">Check-in history</h2>
          @if (detail()!.checkInHistory.length === 0) {
            <p class="client-meta" style="margin: 0;">No check-ins recorded yet. Check-ins will appear here as this client visits.</p>
          } @else {
            <div class="list-stack">
              @for (ci of detail()!.checkInHistory; track ci.id) {
                <div class="list-row">
                  <div>
                    <strong>{{ ci.checkInDate }}</strong>
                    <div class="client-meta">{{ ci.sourceType }} · {{ ci.method }}</div>
                  </div>
                  <span class="client-meta">{{ ci.checkedInAtUtc | date: 'short' }}</span>
                </div>
              }
            </div>
          }
        </section>

        <section class="surface-card">
          <h2 style="margin: 0 0 0.75rem; font-size: 1.15rem;">Follow-up history</h2>
          @if (detail()!.followUps.length === 0) {
            <p class="client-meta" style="margin: 0;">No follow-ups logged yet.</p>
          } @else {
            <div class="list-stack">
              @for (fu of detail()!.followUps; track fu.id) {
                <div class="list-row" style="align-items: flex-start;">
                  <span>{{ fu.note }}</span>
                  <span class="client-meta">{{ fu.followedUpAtUtc | date: 'short' }}</span>
                </div>
              }
            </div>
          }
        </section>
      }

      @if (modalOpen()) {
        <div class="modal-backdrop" (click)="closeFollowUpModal()">
          <div class="modal-panel" role="dialog" aria-modal="true" aria-labelledby="followup-title" (click)="$event.stopPropagation()">
            <h2 id="followup-title" style="margin: 0 0 0.35rem;">Log follow-up</h2>
            <p class="client-meta" style="margin: 0 0 1rem;">Add a short note (required, max 500 characters).</p>

            @if (modalError()) {
              <div class="alert-banner" role="alert">{{ modalError() }}</div>
            }

            <textarea
              class="form-textarea"
              maxlength="500"
              placeholder="e.g. Called to check in, plans to return tomorrow..."
              [ngModel]="note()"
              (ngModelChange)="note.set($event)"
            ></textarea>
            <div class="client-meta" style="text-align: right; margin-top: 0.25rem;">
              {{ note().length }}/500
            </div>

            <div class="modal-actions">
              <button type="button" class="btn" (click)="closeFollowUpModal()" [disabled]="saving()">Cancel</button>
              <button type="button" class="btn btn-primary" (click)="saveFollowUp()" [disabled]="saving()">
                {{ saving() ? 'Saving...' : 'Save follow-up' }}
              </button>
            </div>
          </div>
        </div>
      }
    </div>
  `
})
export class TrainerClientDetail implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly trainerService = inject(TrainerService);

  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly successMessage = signal('');
  protected readonly detail = signal<TrainerClientDetailDto | null>(null);

  protected readonly modalOpen = signal(false);
  protected readonly note = signal('');
  protected readonly modalError = signal('');
  protected readonly saving = signal(false);

  private customerRecordId = 0;

  ngOnInit() {
    this.customerRecordId = Number(this.route.snapshot.paramMap.get('id'));
    this.loadDetail();
  }

  openFollowUpModal() {
    this.note.set('');
    this.modalError.set('');
    this.modalOpen.set(true);
  }

  closeFollowUpModal() {
    this.modalOpen.set(false);
  }

  saveFollowUp() {
    const trimmed = this.note().trim();
    if (!trimmed) {
      this.modalError.set('Please enter a follow-up note.');
      return;
    }

    this.saving.set(true);
    this.modalError.set('');
    this.trainerService.createFollowUp(this.customerRecordId, trimmed).subscribe({
      next: () => {
        this.saving.set(false);
        this.modalOpen.set(false);
        this.successMessage.set('Follow-up saved. Client marked as Contacted.');
        this.loadDetail();
      },
      error: (err: HttpErrorResponse) => {
        this.modalError.set(err.error?.detail ?? "We couldn't save your follow-up.");
        this.saving.set(false);
      }
    });
  }

  private loadDetail() {
    this.loading.set(true);
    this.error.set('');
    this.trainerService.getClientDetail(this.customerRecordId).subscribe({
      next: data => {
        this.detail.set(data);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.error.set(err.error?.detail ?? "We couldn't load this client.");
        this.loading.set(false);
      }
    });
  }
}
