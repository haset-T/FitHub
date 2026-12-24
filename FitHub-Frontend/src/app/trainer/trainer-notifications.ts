import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';

import { TrainerNotificationDto, TrainerService } from './trainer.service';

@Component({
  selector: 'app-trainer-notifications',
  imports: [DatePipe],
  styleUrl: './trainer-shared.css',
  styles: [
    `
      .notif-list {
        display: flex;
        flex-direction: column;
        gap: 0.75rem;
      }

      .notif-item {
        display: flex;
        align-items: flex-start;
        justify-content: space-between;
        gap: 1rem;
        width: 100%;
        text-align: left;
        padding: 1rem 1.15rem;
        border-radius: 0.85rem;
        border: 1px solid var(--border-color, rgba(148, 163, 184, 0.25));
        background: var(--surface-card, var(--card-bg, #fff));
        color: inherit;
        cursor: pointer;
        transition: border-color 0.15s ease, background 0.15s ease, transform 0.15s ease;
      }

      .notif-item:hover {
        border-color: var(--accent, #2563eb);
      }

      .notif-item.is-unread {
        border-color: rgba(239, 68, 68, 0.45);
        background: rgba(239, 68, 68, 0.06);
      }

      .notif-dot {
        flex-shrink: 0;
        width: 0.55rem;
        height: 0.55rem;
        border-radius: 999px;
        margin-top: 0.4rem;
        background: #ef4444;
      }

      .notif-body {
        flex: 1;
        min-width: 0;
      }

      .notif-title {
        display: flex;
        align-items: center;
        gap: 0.5rem;
        font-weight: 600;
        margin-bottom: 0.25rem;
      }

      .notif-message {
        margin: 0;
        font-size: 0.92rem;
        opacity: 0.85;
      }

      .notif-meta {
        flex-shrink: 0;
        text-align: right;
        font-size: 0.8rem;
        opacity: 0.72;
        white-space: nowrap;
      }

      .empty-state {
        text-align: center;
        padding: 2.5rem 1.5rem;
        opacity: 0.8;
      }
    `
  ],
  template: `
    <div class="trainer-page">
      <header class="page-header">
        <div>
          <h1 class="page-title">Notifications</h1>
          <p class="page-subtitle">Client assignments, freezes, and ending-soon alerts.</p>
        </div>
        @if (hasUnread()) {
          <button
            type="button"
            class="btn btn-primary"
            [disabled]="markingAll()"
            (click)="markAllRead()"
          >
            {{ markingAll() ? 'Marking...' : 'Mark all as read' }}
          </button>
        }
      </header>

      @if (loading()) {
        <div class="skeleton"></div>
      } @else if (error()) {
        <div class="alert-banner" role="alert">{{ error() }}</div>
      } @else if (notifications().length === 0) {
        <section class="surface-card empty-state">
          <p style="margin: 0;">You have no notifications yet.</p>
        </section>
      } @else {
        <section class="notif-list" aria-label="Notifications list">
          @for (item of notifications(); track item.id) {
            <button
              type="button"
              class="notif-item"
              [class.is-unread]="!item.isRead"
              (click)="openNotification(item)"
            >
              @if (!item.isRead) {
                <span class="notif-dot" aria-label="Unread"></span>
              }
              <div class="notif-body">
                <div class="notif-title">
                  <span>{{ item.title }}</span>
                </div>
                <p class="notif-message">{{ item.message }}</p>
              </div>
              <div class="notif-meta">
                <div>{{ item.createdAtUtc | date: 'mediumDate' }}</div>
                <div>{{ item.createdAtUtc | date: 'shortTime' }}</div>
              </div>
            </button>
          }
        </section>
      }
    </div>
  `
})
export class TrainerNotifications implements OnInit {
  private readonly trainerService = inject(TrainerService);
  private readonly router = inject(Router);

  protected readonly loading = signal(true);
  protected readonly error = signal('');
  protected readonly markingAll = signal(false);
  protected readonly notifications = signal<TrainerNotificationDto[]>([]);
  protected readonly hasUnread = computed(() => this.notifications().some(n => !n.isRead));

  ngOnInit() {
    this.load();
  }

  protected load() {
    this.loading.set(true);
    this.error.set('');
    this.trainerService.getNotifications().subscribe({
      next: items => {
        this.notifications.set(items);
        this.trainerService.unreadNotificationCount.set(items.filter(i => !i.isRead).length);
        this.loading.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.error.set(err.error?.detail ?? "We couldn't load your notifications.");
        this.loading.set(false);
      }
    });
  }

  protected openNotification(item: TrainerNotificationDto) {
    const navigateIfAllowed = () => {
      if (item.canOpenClient && item.customerRecordId) {
        this.router.navigate(['/trainer/clients', item.customerRecordId]);
      }
    };

    if (item.isRead) {
      navigateIfAllowed();
      return;
    }

    this.trainerService.markNotificationRead(item.id).subscribe({
      next: () => {
        this.notifications.update(list =>
          list.map(n => (n.id === item.id ? { ...n, isRead: true } : n))
        );
        navigateIfAllowed();
      },
      error: () => {
        navigateIfAllowed();
      }
    });
  }

  protected markAllRead() {
    if (this.markingAll() || !this.hasUnread()) {
      return;
    }
    this.markingAll.set(true);
    this.trainerService.markAllNotificationsRead().subscribe({
      next: () => {
        this.notifications.update(list => list.map(n => ({ ...n, isRead: true })));
        this.markingAll.set(false);
      },
      error: (err: HttpErrorResponse) => {
        this.error.set(err.error?.detail ?? "We couldn't mark notifications as read.");
        this.markingAll.set(false);
      }
    });
  }
}
