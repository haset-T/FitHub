import { DecimalPipe } from '@angular/common';
import { Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import {
  AdminMembershipPackageDto,
  AdminPackagesService
} from './admin-packages.service';

export type PackageStatusFilter = 'all' | 'active' | 'inactive';

@Component({
  selector: 'app-admin-packages',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './admin-packages.html',
  styleUrl: './admin-packages.css'
})
export class AdminPackages implements OnInit {
  private service = inject(AdminPackagesService);

  // List state
  protected readonly packages = signal<AdminMembershipPackageDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly listError = signal<string | null>(null);
  protected readonly statusFilter = signal<PackageStatusFilter>('all');

  protected readonly filteredPackages = computed(() => {
    const filter = this.statusFilter();
    const all = this.packages();
    if (filter === 'active') {
      return all.filter(p => p.isActive);
    }
    if (filter === 'inactive') {
      return all.filter(p => !p.isActive);
    }
    return all;
  });

  // Create / Edit dialog state
  protected readonly formModalOpen = signal(false);
  protected readonly editingPackage = signal<AdminMembershipPackageDto | null>(null);
  protected readonly formName = signal('');
  protected readonly formDuration = signal<number | string>(1);
  protected readonly formPrice = signal<number | string>('');
  protected readonly formTouched = signal(false);
  protected readonly formSaving = signal(false);
  protected readonly formError = signal<string | null>(null);

  protected readonly nameError = computed<string | null>(() => {
    const trimmed = this.formName().trim();
    if (!trimmed) {
      return 'Please enter a package name.';
    }
    if (trimmed.length > 100) {
      return 'The package name can be at most 100 characters.';
    }
    return null;
  });

  protected readonly durationError = computed<string | null>(() => {
    const raw = this.formDuration();
    if (raw === '' || raw === null || raw === undefined) {
      return 'Duration must be a whole number from 1 to 24 months.';
    }
    const num = Number(raw);
    if (!Number.isInteger(num) || num < 1 || num > 24) {
      return 'Duration must be a whole number from 1 to 24 months.';
    }
    return null;
  });

  protected readonly priceError = computed<string | null>(() => {
    const raw = this.formPrice();
    if (raw === '' || raw === null || raw === undefined) {
      return 'Price must be from 0.01 to 1,000,000.';
    }
    const num = Number(raw);
    if (!Number.isFinite(num) || num < 0.01 || num > 1000000) {
      return 'Price must be from 0.01 to 1,000,000.';
    }
    return null;
  });

  protected readonly isFormValid = computed(
    () => !this.nameError() && !this.durationError() && !this.priceError()
  );

  // Confirm activate / deactivate dialog state
  protected readonly confirmTarget = signal<AdminMembershipPackageDto | null>(null);
  protected readonly confirmSaving = signal(false);
  protected readonly confirmError = signal<string | null>(null);

  ngOnInit() {
    this.loadPackages();
  }

  @HostListener('document:keydown.escape')
  onEscapeKey() {
    if (this.formModalOpen() && !this.formSaving()) {
      this.closeFormModal();
      return;
    }
    if (this.confirmTarget() && !this.confirmSaving()) {
      this.closeConfirmModal();
    }
  }

  protected loadPackages() {
    this.loading.set(true);
    this.listError.set(null);

    this.service.listAll().subscribe({
      next: items => {
        this.packages.set(items);
        this.loading.set(false);
      },
      error: err => {
        this.listError.set(
          this.service.extractErrorMessage(err, "We couldn't load membership packages. Please try again.")
        );
        this.loading.set(false);
      }
    });
  }

  protected formatDuration(months: number): string {
    return months === 1 ? '1 month' : `${months} months`;
  }

  protected openCreateModal() {
    this.editingPackage.set(null);
    this.formName.set('');
    this.formDuration.set(1);
    this.formPrice.set('');
    this.formTouched.set(false);
    this.formError.set(null);
    this.formModalOpen.set(true);
  }

  protected openEditModal(pkg: AdminMembershipPackageDto) {
    this.editingPackage.set(pkg);
    this.formName.set(pkg.name);
    this.formDuration.set(pkg.durationInMonths);
    this.formPrice.set(pkg.price);
    this.formTouched.set(false);
    this.formError.set(null);
    this.formModalOpen.set(true);
  }

  protected closeFormModal() {
    if (this.formSaving()) {
      return;
    }
    this.formModalOpen.set(false);
  }

  protected savePackage() {
    this.formTouched.set(true);
    if (!this.isFormValid() || this.formSaving()) {
      return;
    }

    const payload = {
      name: this.formName().trim(),
      durationInMonths: Number(this.formDuration()),
      price: Number(this.formPrice())
    };

    this.formSaving.set(true);
    this.formError.set(null);

    const target = this.editingPackage();
    const request$ = target
      ? this.service.update(target.id, payload)
      : this.service.create(payload);

    request$.subscribe({
      next: () => {
        this.formSaving.set(false);
        this.formModalOpen.set(false);
        this.loadPackages();
      },
      error: err => {
        this.formSaving.set(false);
        this.formError.set(
          this.service.extractErrorMessage(
            err,
            target ? "We couldn't update this package. Please try again." : "We couldn't create this package. Please try again."
          )
        );
      }
    });
  }

  protected openConfirmModal(pkg: AdminMembershipPackageDto) {
    this.confirmTarget.set(pkg);
    this.confirmError.set(null);
  }

  protected closeConfirmModal() {
    if (this.confirmSaving()) {
      return;
    }
    this.confirmTarget.set(null);
  }

  protected confirmToggleActive() {
    const target = this.confirmTarget();
    if (!target || this.confirmSaving()) {
      return;
    }

    this.confirmSaving.set(true);
    this.confirmError.set(null);

    const request$ = target.isActive
      ? this.service.deactivate(target.id)
      : this.service.reactivate(target.id);

    request$.subscribe({
      next: () => {
        this.confirmSaving.set(false);
        this.confirmTarget.set(null);
        this.loadPackages();
      },
      error: err => {
        this.confirmSaving.set(false);
        this.confirmError.set(
          this.service.extractErrorMessage(
            err,
            target.isActive
              ? "We couldn't deactivate this package. Please try again."
              : "We couldn't activate this package. Please try again."
          )
        );
      }
    });
  }
}
