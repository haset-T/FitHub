import { Component, DestroyRef, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Subject, debounceTime, distinctUntilChanged, switchMap, tap, catchError, of } from 'rxjs';

import { ReceptionTrainer, ReceptionistTrainersService } from './receptionist-trainers.service';

export type TrainerStatusFilter = 'all' | 'active' | 'inactive';

const DAY_ORDER = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];
const DAY_SHORT: Record<string, string> = {
  Monday: 'Mon',
  Tuesday: 'Tue',
  Wednesday: 'Wed',
  Thursday: 'Thu',
  Friday: 'Fri',
  Saturday: 'Sat',
  Sunday: 'Sun'
};

@Component({
  selector: 'app-trainers-page',
  imports: [FormsModule],
  templateUrl: './trainers-page.html',
  styleUrl: './trainers-page.css'
})
export class TrainersPage implements OnInit {
  private service = inject(ReceptionistTrainersService);
  private destroyRef = inject(DestroyRef);

  protected readonly trainers = signal<ReceptionTrainer[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');
  protected readonly searchQuery = signal('');
  protected readonly statusFilter = signal<TrainerStatusFilter>('all');
  protected readonly failedPhotos = signal<Record<number, boolean>>({});

  private readonly search$ = new Subject<{ search: string; includeInactive: boolean }>();

  protected readonly hasInactiveTrainers = computed(() =>
    this.trainers().some(t => !t.isActive)
  );

  protected readonly filteredTrainers = computed(() => {
    const filter = this.statusFilter();
    const list = this.trainers();
    if (filter === 'active') {
      return list.filter(t => t.isActive);
    }
    if (filter === 'inactive') {
      return list.filter(t => !t.isActive);
    }
    return list;
  });

  protected readonly skeletonItems = [1, 2, 3, 4, 5, 6];

  ngOnInit() {
    this.search$
      .pipe(
        debounceTime(300),
        distinctUntilChanged((a, b) => a.search === b.search && a.includeInactive === b.includeInactive),
        tap(() => {
          this.isLoading.set(true);
          this.errorMessage.set('');
        }),
        switchMap(({ search, includeInactive }) =>
          this.service.getTrainers({ search, includeInactive }).pipe(
            catchError(() => {
              this.errorMessage.set("We couldn't load trainers. Please try again.");
              this.isLoading.set(false);
              return of(null);
            })
          )
        ),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(items => {
        if (items !== null) {
          this.trainers.set(items);
          this.isLoading.set(false);
        }
      });

    this.loadImmediate();
  }

  protected onSearchChange(value: string) {
    this.searchQuery.set(value);
    this.search$.next({ search: value, includeInactive: true });
  }

  protected setFilter(filter: TrainerStatusFilter) {
    this.statusFilter.set(filter);
  }

  protected refresh() {
    this.loadImmediate();
  }

  protected onPhotoError(trainerId: number) {
    this.failedPhotos.update(prev => ({ ...prev, [trainerId]: true }));
  }

  protected showPhoto(trainer: ReceptionTrainer): boolean {
    return !!trainer.photoUrl && !this.failedPhotos()[trainer.id];
  }

  protected initials(fullName: string): string {
    const parts = fullName.trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'T';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[parts.length - 1][0]).toUpperCase();
  }

  protected formatHours(trainer: ReceptionTrainer): string {
    if (!trainer.shifts || trainer.shifts.length === 0) {
      return '';
    }
    const sorted = [...trainer.shifts].sort(
      (a, b) => DAY_ORDER.indexOf(a.dayOfWeek) - DAY_ORDER.indexOf(b.dayOfWeek)
    );
    return sorted
      .map(s => `${DAY_SHORT[s.dayOfWeek] ?? s.dayOfWeek} ${s.startTime.slice(0, 5)}–${s.endTime.slice(0, 5)}`)
      .join(', ');
  }

  private loadImmediate() {
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.service
      .getTrainers({ search: this.searchQuery(), includeInactive: true })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: items => {
          this.trainers.set(items);
          this.isLoading.set(false);
        },
        error: () => {
          this.errorMessage.set("We couldn't load trainers. Please try again.");
          this.isLoading.set(false);
        }
      });
  }
}
