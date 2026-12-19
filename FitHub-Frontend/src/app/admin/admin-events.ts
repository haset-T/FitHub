import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, HostListener, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';

import {
  AdminEventDto,
  AdminEventsService,
  EventStatus
} from './admin-events.service';

export type EventStatusFilter = 'all' | EventStatus;

const MONTH_NAMES = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

@Component({
  selector: 'app-admin-events',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './admin-events.html',
  styleUrl: './admin-events.css'
})
export class AdminEvents implements OnInit {
  private service = inject(AdminEventsService);

  protected readonly events = signal<AdminEventDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly listError = signal<string | null>(null);
  protected readonly statusFilter = signal<EventStatusFilter>('all');

  protected readonly filteredEvents = computed(() => {
    const filter = this.statusFilter();
    const all = this.events();
    if (filter === 'all') {
      return all;
    }
    return all.filter(e => e.status === filter);
  });

  // Create / Edit modal state
  protected readonly dialogOpen = signal(false);
  protected readonly editingEvent = signal<AdminEventDto | null>(null);
  protected readonly formTitle = signal('');
  protected readonly formDescription = signal('');
  protected readonly formPlace = signal('');
  protected readonly formStartDate = signal('');
  protected readonly formStartTime = signal('');
  protected readonly formEndDate = signal('');
  protected readonly formEndTime = signal('');
  protected readonly saving = signal(false);
  protected readonly formErrors = signal<string[]>([]);
  private readonly modalScrollBody = viewChild<ElementRef<HTMLElement>>('modalScrollBody');

  // Confirm Cancel / Delete modal state
  protected readonly confirmAction = signal<'cancel' | 'delete' | null>(null);
  protected readonly confirmTarget = signal<AdminEventDto | null>(null);
  protected readonly confirming = signal(false);
  protected readonly confirmError = signal<string | null>(null);

  ngOnInit() {
    this.loadEvents();
  }

  @HostListener('document:keydown.escape')
  onEscape() {
    if (this.confirmAction() && !this.confirming()) {
      this.closeConfirm();
      return;
    }
    if (this.dialogOpen() && !this.saving()) {
      this.closeDialog();
    }
  }

  loadEvents() {
    this.loading.set(true);
    this.listError.set(null);

    this.service.listAll().subscribe({
      next: list => {
        this.events.set(list);
        this.loading.set(false);
      },
      error: err => {
        this.listError.set(this.extractErrors(err, 'Could not load events.')[0]);
        this.loading.set(false);
      }
    });
  }

  openCreate() {
    this.editingEvent.set(null);
    this.formTitle.set('');
    this.formDescription.set('');
    this.formPlace.set('');
    this.formStartDate.set('');
    this.formStartTime.set('');
    this.formEndDate.set('');
    this.formEndTime.set('');
    this.formErrors.set([]);
    this.dialogOpen.set(true);
  }

  openEdit(ev: AdminEventDto) {
    this.editingEvent.set(ev);
    this.formTitle.set(ev.title);
    this.formDescription.set(ev.description);
    this.formPlace.set(ev.place ?? '');
    this.formStartDate.set(ev.startDate);
    this.formStartTime.set(ev.startTime);
    this.formEndDate.set(ev.endDate);
    this.formEndTime.set(ev.endTime);
    this.formErrors.set([]);
    this.dialogOpen.set(true);
  }

  closeDialog() {
    this.dialogOpen.set(false);
    this.editingEvent.set(null);
    this.formErrors.set([]);
  }

  clearFormErrors() {
    if (this.formErrors().length > 0) {
      this.formErrors.set([]);
    }
  }

  saveEvent() {
    if (this.saving()) {
      return;
    }

    this.saving.set(true);
    this.formErrors.set([]);

    const request = {
      title: this.formTitle().trim(),
      description: this.formDescription().trim(),
      place: this.formPlace().trim() || null,
      startDate: this.formStartDate(),
      startTime: this.formStartTime(),
      endDate: this.formEndDate(),
      endTime: this.formEndTime()
    };

    const editing = this.editingEvent();
    const obs = editing
      ? this.service.update(editing.id, request)
      : this.service.create(request);

    obs.subscribe({
      next: saved => {
        this.saving.set(false);
        if (editing) {
          this.events.update(list => list.map(e => (e.id === saved.id ? saved : e)));
        } else {
          this.events.update(list => [saved, ...list]);
        }
        this.closeDialog();
      },
      error: err => {
        this.saving.set(false);
        this.formErrors.set(this.extractErrors(err, 'Could not save event.'));
        setTimeout(() => {
          const el = this.modalScrollBody()?.nativeElement;
          if (el) {
            el.scrollTop = 0;
          }
        }, 0);
      }
    });
  }

  openConfirm(ev: AdminEventDto, action: 'cancel' | 'delete') {
    this.confirmTarget.set(ev);
    this.confirmAction.set(action);
    this.confirmError.set(null);
  }

  closeConfirm() {
    this.confirmAction.set(null);
    this.confirmTarget.set(null);
    this.confirmError.set(null);
  }

  runConfirm() {
    const target = this.confirmTarget();
    const action = this.confirmAction();
    if (!target || !action || this.confirming()) {
      return;
    }

    this.confirming.set(true);
    this.confirmError.set(null);

    if (action === 'cancel') {
      this.service.cancel(target.id).subscribe({
        next: updated => {
          this.confirming.set(false);
          this.events.update(list => list.map(e => (e.id === updated.id ? updated : e)));
          this.closeConfirm();
        },
        error: err => {
          this.confirming.set(false);
          this.confirmError.set(this.extractErrors(err, 'Could not cancel event.')[0]);
        }
      });
    } else {
      this.service.delete(target.id).subscribe({
        next: () => {
          this.confirming.set(false);
          this.events.update(list => list.filter(e => e.id !== target.id));
          this.closeConfirm();
        },
        error: err => {
          this.confirming.set(false);
          this.confirmError.set(this.extractErrors(err, 'Could not delete event.')[0]);
        }
      });
    }
  }

  formatDateText(yyyyMmDd: string): string {
    const parts = yyyyMmDd.split('-');
    if (parts.length !== 3) {
      return yyyyMmDd;
    }
    const monthIndex = Number(parts[1]) - 1;
    const day = Number(parts[2]);
    const month = MONTH_NAMES[monthIndex] ?? parts[1];
    return `${month} ${day}, ${parts[0]}`;
  }

  private extractErrors(err: unknown, fallback: string): string[] {
    if (err instanceof HttpErrorResponse) {
      const detail = err.error?.detail;
      if (typeof detail === 'string' && detail.trim()) {
        return [detail];
      }
      const errors = err.error?.errors;
      if (errors && typeof errors === 'object') {
        const messages = Object.values(errors)
          .flat()
          .filter((m): m is string => typeof m === 'string' && m.trim().length > 0);
        if (messages.length > 0) {
          return messages;
        }
      }
    }
    return [fallback];
  }
}
