import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, HostListener, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';

import {
  AdminMachineDto,
  AdminMachinesService,
  MUSCLE_GROUP_OPTIONS,
  MuscleGroup
} from './admin-machines.service';

export type MachineStatusFilter = 'all' | 'active' | 'inactive';

function extractYouTubeId(rawUrl: string | null): string | null {
  if (!rawUrl) {
    return null;
  }

  let uri: URL;
  try {
    uri = new URL(rawUrl);
  } catch {
    return null;
  }

  if (uri.protocol !== 'https:') {
    return null;
  }

  const host = uri.hostname.toLowerCase();
  if (!['youtube.com', 'www.youtube.com', 'm.youtube.com', 'youtu.be'].includes(host)) {
    return null;
  }

  const path = uri.pathname.replace(/^\/+/, '');
  let id: string | null = null;

  if (host === 'youtu.be') {
    id = path.split('/')[0] ?? null;
  } else if (path.toLowerCase().startsWith('embed/')) {
    id = path.slice('embed/'.length).split('/')[0] ?? null;
  } else if (path.toLowerCase() === 'watch') {
    id = uri.searchParams.get('v');
  }

  if (!id || !/^[A-Za-z0-9_-]{11}$/.test(id)) {
    return null;
  }

  return id;
}

@Component({
  selector: 'app-admin-machines',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './admin-machines.html',
  styleUrl: './admin-machines.css'
})
export class AdminMachines implements OnInit {
  private service = inject(AdminMachinesService);
  private sanitizer = inject(DomSanitizer);

  protected readonly muscleGroups = MUSCLE_GROUP_OPTIONS;

  protected readonly machines = signal<AdminMachineDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly listError = signal<string | null>(null);
  protected readonly statusFilter = signal<MachineStatusFilter>('all');

  protected readonly filteredMachines = computed(() => {
    const filter = this.statusFilter();
    const all = this.machines();
    if (filter === 'active') {
      return all.filter(m => m.isActive);
    }
    if (filter === 'inactive') {
      return all.filter(m => !m.isActive);
    }
    return all;
  });

  // Create / Edit dialog state
  protected readonly dialogOpen = signal(false);
  protected readonly editingMachine = signal<AdminMachineDto | null>(null);
  protected readonly formName = signal('');
  protected readonly formMuscleGroup = signal<MuscleGroup>(0);
  protected readonly formShortDescription = signal('');
  protected readonly formHowToUseSteps = signal('');
  protected readonly formYouTubeUrl = signal('');
  protected readonly saving = signal(false);
  protected readonly formErrors = signal<string[]>([]);

  // Video upload / preview state
  protected readonly uploadingVideo = signal(false);
  protected readonly videoError = signal<string | null>(null);
  protected readonly previewMachine = signal<AdminMachineDto | null>(null);
  private readonly modalScrollBody = viewChild<ElementRef<HTMLElement>>('modalScrollBody');

  ngOnInit() {
    this.loadMachines();
  }

  @HostListener('document:keydown.escape')
  onEscape() {
    if (this.previewMachine()) {
      this.closePreview();
      return;
    }
    if (this.dialogOpen() && !this.saving() && !this.uploadingVideo()) {
      this.closeDialog();
    }
  }

  loadMachines() {
    this.loading.set(true);
    this.listError.set(null);

    this.service.listAll().subscribe({
      next: list => {
        this.machines.set(list);
        this.loading.set(false);
      },
      error: err => {
        this.listError.set(this.extractError(err, 'Could not load machines.'));
        this.loading.set(false);
      }
    });
  }

  openCreate() {
    this.editingMachine.set(null);
    this.formName.set('');
    this.formMuscleGroup.set(0);
    this.formShortDescription.set('');
    this.formHowToUseSteps.set('');
    this.formYouTubeUrl.set('');
    this.formErrors.set([]);
    this.videoError.set(null);
    this.dialogOpen.set(true);
  }

  openEdit(machine: AdminMachineDto) {
    this.editingMachine.set(machine);
    this.formName.set(machine.name);
    this.formMuscleGroup.set(machine.muscleGroup);
    this.formShortDescription.set(machine.shortDescription);
    this.formHowToUseSteps.set(machine.howToUseSteps);
    this.formYouTubeUrl.set(machine.youTubeUrl ?? '');
    this.formErrors.set([]);
    this.videoError.set(null);
    this.dialogOpen.set(true);
  }

  closeDialog() {
    this.dialogOpen.set(false);
    this.editingMachine.set(null);
    this.formErrors.set([]);
    this.videoError.set(null);
  }

  clearDialogErrors() {
    if (this.formErrors().length > 0) {
      this.formErrors.set([]);
    }
    if (this.videoError()) {
      this.videoError.set(null);
    }
  }

  saveMachine() {
    if (this.saving()) {
      return;
    }

    this.saving.set(true);
    this.formErrors.set([]);

    const request = {
      name: this.formName().trim(),
      muscleGroup: Number(this.formMuscleGroup()) as MuscleGroup,
      shortDescription: this.formShortDescription().trim(),
      howToUseSteps: this.formHowToUseSteps().trim(),
      youTubeUrl: this.formYouTubeUrl().trim() || null
    };

    const editing = this.editingMachine();
    const obs = editing
      ? this.service.update(editing.id, request)
      : this.service.create(request);

    obs.subscribe({
      next: saved => {
        this.saving.set(false);
        if (editing) {
          this.machines.update(list => list.map(m => (m.id === saved.id ? saved : m)));
        } else {
          this.machines.update(list => [saved, ...list]);
        }
        this.closeDialog();
      },
      error: err => {
        this.saving.set(false);
        this.formErrors.set(this.extractErrors(err, 'Could not save machine.'));
        this.scrollModalToTop();
      }
    });
  }

  toggleActive(machine: AdminMachineDto) {
    const obs = machine.isActive
      ? this.service.deactivate(machine.id)
      : this.service.reactivate(machine.id);

    obs.subscribe({
      next: updated => {
        this.machines.update(list => list.map(m => (m.id === updated.id ? updated : m)));
      },
      error: err => {
        this.listError.set(this.extractError(err, 'Could not update machine status.'));
      }
    });
  }

  onVideoSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';

    const editing = this.editingMachine();
    if (!file || !editing || this.uploadingVideo()) {
      return;
    }

    this.uploadingVideo.set(true);
    this.videoError.set(null);

    this.service.uploadVideo(editing.id, file).subscribe({
      next: updated => {
        this.uploadingVideo.set(false);
        this.editingMachine.set(updated);
        this.machines.update(list => list.map(m => (m.id === updated.id ? updated : m)));
      },
      error: err => {
        this.uploadingVideo.set(false);
        this.videoError.set(this.extractError(err, 'Could not upload video.'));
        this.scrollModalToTop();
      }
    });
  }

  removeVideo() {
    const editing = this.editingMachine();
    if (!editing || this.uploadingVideo()) {
      return;
    }

    this.uploadingVideo.set(true);
    this.videoError.set(null);

    this.service.removeVideo(editing.id).subscribe({
      next: updated => {
        this.uploadingVideo.set(false);
        this.editingMachine.set(updated);
        this.machines.update(list => list.map(m => (m.id === updated.id ? updated : m)));
      },
      error: err => {
        this.uploadingVideo.set(false);
        this.videoError.set(this.extractError(err, 'Could not remove video.'));
        this.scrollModalToTop();
      }
    });
  }

  openPreview(machine: AdminMachineDto) {
    this.previewMachine.set(machine);
  }

  closePreview() {
    this.previewMachine.set(null);
  }

  getSafeYouTubeEmbedUrl(url: string | null): SafeResourceUrl | null {
    const id = extractYouTubeId(url);
    if (!id) {
      return null;
    }
    return this.sanitizer.bypassSecurityTrustResourceUrl(
      `https://www.youtube-nocookie.com/embed/${id}`
    );
  }

  muscleGroupLabel(group: MuscleGroup): string {
    return this.muscleGroups.find(g => g.value === group)?.label ?? 'Unknown';
  }

  private scrollModalToTop() {
    const el = this.modalScrollBody()?.nativeElement;
    if (el) {
      el.scrollTop = 0;
    }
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

  private extractError(err: unknown, fallback: string): string {
    return this.extractErrors(err, fallback)[0];
  }
}
