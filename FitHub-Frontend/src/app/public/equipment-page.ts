import { HttpClient } from '@angular/common/http';
import { Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslatePipe } from '@ngx-translate/core';

import { MUSCLE_GROUP_OPTIONS, MuscleGroup } from '../admin/admin-machines.service';

export interface PublicMachine {
  id: number;
  name: string;
  muscleGroup: MuscleGroup;
  shortDescription: string;
  howToUseSteps: string;
  youTubeUrl: string | null;
  hasUploadedVideo: boolean;
  hasImage: boolean;
}

@Component({
  selector: 'app-equipment-page',
  imports: [FormsModule, TranslatePipe],
  templateUrl: './equipment-page.html',
  styleUrls: ['./public-shared.css', './equipment-page.css']
})
export class EquipmentPage implements OnInit {
  private readonly http = inject(HttpClient);

  protected readonly loading = signal(true);
  protected readonly loadError = signal(false);
  protected readonly machines = signal<PublicMachine[]>([]);

  protected readonly searchQuery = signal('');
  protected readonly selectedGroup = signal<MuscleGroup | null>(null);
  protected readonly selectedMachine = signal<PublicMachine | null>(null);
  protected readonly brokenImages = signal<Set<number>>(new Set());

  protected readonly groupOptions = computed(() => {
    const present = new Set(this.machines().map(m => m.muscleGroup));
    return MUSCLE_GROUP_OPTIONS.filter(opt => present.has(opt.value));
  });

  protected readonly filteredMachines = computed(() => {
    const q = this.searchQuery().trim().toLowerCase();
    const group = this.selectedGroup();

    return this.machines().filter(m => {
      if (group !== null && m.muscleGroup !== group) return false;
      if (q) {
        const hay = `${m.name} ${m.shortDescription ?? ''}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });
  });

  protected readonly hasActiveFilters = computed(() =>
    Boolean(this.searchQuery().trim() || this.selectedGroup() !== null)
  );

  ngOnInit() {
    this.loadMachines();
  }

  protected loadMachines() {
    this.loading.set(true);
    this.loadError.set(false);
    this.http.get<PublicMachine[]>('/api/machines').subscribe({
      next: list => {
        this.machines.set(list ?? []);
        this.loading.set(false);
      },
      error: () => {
        this.loadError.set(true);
        this.loading.set(false);
      }
    });
  }

  protected clearFilters() {
    this.searchQuery.set('');
    this.selectedGroup.set(null);
  }

  protected selectGroup(group: MuscleGroup | null) {
    this.selectedGroup.set(this.selectedGroup() === group ? null : group);
  }

  protected openMachine(machine: PublicMachine) {
    this.selectedMachine.set(machine);
  }

  protected closeModal() {
    this.selectedMachine.set(null);
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.selectedMachine()) {
      this.closeModal();
    }
  }

  protected imageUrl(id: number): string {
    return `/api/machines/${id}/image`;
  }

  protected videoUrl(id: number): string {
    return `/api/machines/${id}/video`;
  }

  protected onImageError(id: number) {
    this.brokenImages.update(prev => {
      const next = new Set(prev);
      next.add(id);
      return next;
    });
  }

  protected showImage(machine: PublicMachine): boolean {
    return machine.hasImage && !this.brokenImages().has(machine.id);
  }

  protected initialsFor(name: string): string {
    const parts = (name ?? '').trim().split(/\s+/).filter(Boolean);
    if (parts.length === 0) return 'EQ';
    if (parts.length === 1) return parts[0].slice(0, 2).toUpperCase();
    return (parts[0][0] + parts[1][0]).toUpperCase();
  }

  protected stepsFor(machine: PublicMachine): string[] {
    return (machine.howToUseSteps ?? '')
      .split(/\r?\n/)
      .map(s => s.trim().replace(/^\d+[.)]\s+/, ''))
      .filter(Boolean);
  }
}
