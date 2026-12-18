import { Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Observable } from 'rxjs';

import { AdminMembershipPackageDto } from './admin-packages.service';
import {
  AdminDiscountsService,
  DiscountOfferAdminDto,
  DiscountStatusFilter
} from './admin-discounts.service';

const MONTH_SHORT = [
  'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun',
  'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'
];

interface PickerRow {
  membershipPackageId: number | null;
  percentage: number | string;
}

type ConfirmMode = 'end' | 'delete';

@Component({
  selector: 'app-admin-discounts',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './admin-discounts.html',
  styleUrl: './admin-discounts.css'
})
export class AdminDiscounts implements OnInit {
  private service = inject(AdminDiscountsService);

  // List state
  protected readonly offers = signal<DiscountOfferAdminDto[]>([]);
  protected readonly allPackages = signal<AdminMembershipPackageDto[]>([]);
  protected readonly loading = signal(true);
  protected readonly listError = signal<string | null>(null);
  protected readonly statusFilter = signal<DiscountStatusFilter>('all');

  // Create / Edit dialog state
  protected readonly formModalOpen = signal(false);
  protected readonly editingOffer = signal<DiscountOfferAdminDto | null>(null);
  protected readonly formName = signal('');
  protected readonly formStartDate = signal('');
  protected readonly formEndDate = signal('');
  protected readonly formRows = signal<PickerRow[]>([]);
  protected readonly formTouched = signal(false);
  protected readonly formSaving = signal(false);
  protected readonly formError = signal<string | null>(null);

  protected readonly isEditingRunning = computed(
    () => this.editingOffer()?.status === 'running'
  );

  protected readonly nameError = computed<string | null>(() => {
    const trimmed = this.formName().trim();
    if (!trimmed) {
      return 'Please enter an offer name.';
    }
    if (trimmed.length > 100) {
      return 'The offer name can be at most 100 characters.';
    }
    return null;
  });

  protected readonly startDateError = computed<string | null>(() => {
    if (!this.formStartDate()) {
      return 'Please choose a start date.';
    }
    return null;
  });

  protected readonly endDateError = computed<string | null>(() => {
    const start = this.formStartDate();
    const end = this.formEndDate();
    if (!end) {
      return 'Please choose an end date.';
    }
    if (start && end < start) {
      return "The end date can't be before the start date.";
    }
    return null;
  });

  protected readonly packagesError = computed<string | null>(() => {
    const rows = this.formRows();
    if (rows.length === 0) {
      return 'Please select at least one package.';
    }
    const seen = new Set<number>();
    for (const row of rows) {
      if (row.membershipPackageId === null || row.membershipPackageId === undefined) {
        return 'Please choose a package for each row.';
      }
      if (seen.has(row.membershipPackageId)) {
        return "A package can't appear twice in the same offer.";
      }
      seen.add(row.membershipPackageId);

      const pctErr = this.rowPercentageError(row.percentage);
      if (pctErr) {
        return pctErr;
      }
    }
    return null;
  });

  protected readonly isFormValid = computed(
    () =>
      !this.nameError() &&
      !this.startDateError() &&
      !this.endDateError() &&
      !this.packagesError()
  );

  protected readonly availableForNewRow = computed(() => {
    const selectedIds = new Set(
      this.formRows()
        .map(r => r.membershipPackageId)
        .filter((id): id is number => id !== null)
    );
    const linkedIds = new Set(
      this.editingOffer()?.packages.map(p => p.membershipPackageId) ?? []
    );
    return this.allPackages().filter(
      p => (p.isActive || linkedIds.has(p.id)) && !selectedIds.has(p.id)
    );
  });

  // Confirm End / Delete dialog state
  protected readonly confirmTarget = signal<DiscountOfferAdminDto | null>(null);
  protected readonly confirmMode = signal<ConfirmMode>('end');
  protected readonly confirmSaving = signal(false);
  protected readonly confirmError = signal<string | null>(null);

  ngOnInit() {
    this.loadOffers();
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

  protected onStatusFilterChange(value: DiscountStatusFilter) {
    this.statusFilter.set(value);
    this.loadOffers();
  }

  protected loadOffers() {
    this.loading.set(true);
    this.listError.set(null);

    this.service.listOffers(this.statusFilter()).subscribe({
      next: items => {
        this.offers.set(items);
        this.loading.set(false);
      },
      error: err => {
        this.listError.set(
          this.service.extractErrorMessage(err, "We couldn't load discount offers. Please try again.")
        );
        this.loading.set(false);
      }
    });
  }

  private loadPackages() {
    this.service.listPackages().subscribe({
      next: items => this.allPackages.set(items),
      error: () => {}
    });
  }

  protected formatStatusLabel(status: DiscountOfferAdminDto['status']): string {
    if (status === 'upcoming') return 'Upcoming';
    if (status === 'running') return 'Running';
    return 'Ended';
  }

  protected formatPercentage(value: number): string {
    return `${Number(value)}%`;
  }

  protected formatDate(ymd: string): string {
    const parts = ymd.split('-');
    if (parts.length !== 3) return ymd;
    const year = Number(parts[0]);
    const month = Number(parts[1]);
    const day = Number(parts[2]);
    const monthName = MONTH_SHORT[month - 1];
    if (!monthName || !year || !day) return ymd;
    return `${day} ${monthName} ${year}`;
  }

  protected dateHint(offer: DiscountOfferAdminDto): string {
    if (offer.status === 'ended') {
      return 'Ended';
    }
    const today = this.todayEthiopiaYmd();
    if (offer.status === 'upcoming') {
      const days = this.diffDays(today, offer.startDate);
      if (days <= 0) return 'Starts today';
      return days === 1 ? 'Starts in 1 day' : `Starts in ${days} days`;
    }
    const days = this.diffDays(today, offer.endDate);
    if (days <= 0) return 'Ends today';
    return days === 1 ? 'Ends in 1 day' : `Ends in ${days} days`;
  }

  private todayEthiopiaYmd(): string {
    return new Intl.DateTimeFormat('en-CA', {
      timeZone: 'Africa/Addis_Ababa',
      year: 'numeric',
      month: '2-digit',
      day: '2-digit'
    }).format(new Date());
  }

  private diffDays(fromYmd: string, toYmd: string): number {
    const fromMs = this.ymdToUtcMs(fromYmd);
    const toMs = this.ymdToUtcMs(toYmd);
    return Math.round((toMs - fromMs) / 86400000);
  }

  private ymdToUtcMs(ymd: string): number {
    const [y, m, d] = ymd.split('-').map(Number);
    return Date.UTC(y, m - 1, d);
  }

  protected rowPercentageError(raw: number | string): string | null {
    if (raw === '' || raw === null || raw === undefined) {
      return 'Percentage must be from 0.01 to 99.99.';
    }
    const num = Number(raw);
    if (!Number.isFinite(num) || num < 0.01 || num > 99.99) {
      return 'Percentage must be from 0.01 to 99.99.';
    }
    if (Math.round(num * 100) !== num * 100) {
      return 'A percentage can have at most 2 decimal places.';
    }
    return null;
  }

  protected packagesForRow(rowIndex: number): AdminMembershipPackageDto[] {
    const rows = this.formRows();
    const currentId = rows[rowIndex]?.membershipPackageId;
    const otherSelected = new Set(
      rows
        .filter((_, idx) => idx !== rowIndex)
        .map(r => r.membershipPackageId)
        .filter((id): id is number => id !== null)
    );
    const linkedIds = new Set(
      this.editingOffer()?.packages.map(p => p.membershipPackageId) ?? []
    );

    return this.allPackages().filter(
      p => (p.isActive || linkedIds.has(p.id)) && (!otherSelected.has(p.id) || p.id === currentId)
    );
  }

  protected openCreateModal() {
    this.editingOffer.set(null);
    this.formName.set('');
    const today = this.todayEthiopiaYmd();
    this.formStartDate.set(today);
    this.formEndDate.set(today);
    const firstActive = this.allPackages().find(p => p.isActive);
    this.formRows.set(
      firstActive ? [{ membershipPackageId: firstActive.id, percentage: 10 }] : []
    );
    this.formTouched.set(false);
    this.formError.set(null);
    this.formModalOpen.set(true);
  }

  protected openEditModal(offer: DiscountOfferAdminDto) {
    this.editingOffer.set(offer);
    this.formName.set(offer.name);
    this.formStartDate.set(offer.startDate);
    this.formEndDate.set(offer.endDate);
    this.formRows.set(
      offer.packages.map(p => ({
        membershipPackageId: p.membershipPackageId,
        percentage: Number(p.percentage)
      }))
    );
    this.formTouched.set(false);
    this.formError.set(null);
    this.formModalOpen.set(true);
  }

  protected closeFormModal() {
    if (this.formSaving()) return;
    this.formModalOpen.set(false);
  }

  protected addPackageRow() {
    const next = this.availableForNewRow()[0];
    if (!next) return;
    this.formRows.update(rows => [...rows, { membershipPackageId: next.id, percentage: 10 }]);
  }

  protected removePackageRow(index: number) {
    this.formRows.update(rows => rows.filter((_, i) => i !== index));
  }

  protected updateRowPackage(index: number, packageId: number | string) {
    const numId = Number(packageId);
    this.formRows.update(rows =>
      rows.map((r, i) => (i === index ? { ...r, membershipPackageId: numId } : r))
    );
  }

  protected updateRowPercentage(index: number, value: number | string) {
    this.formRows.update(rows =>
      rows.map((r, i) => (i === index ? { ...r, percentage: value } : r))
    );
  }

  protected saveOffer() {
    this.formTouched.set(true);
    if (!this.isFormValid() || this.formSaving()) {
      return;
    }

    const payload = {
      name: this.formName().trim(),
      startDate: this.formStartDate(),
      endDate: this.formEndDate(),
      packages: this.formRows().map(r => ({
        membershipPackageId: Number(r.membershipPackageId),
        percentage: Number(r.percentage)
      }))
    };

    this.formSaving.set(true);
    this.formError.set(null);

    const target = this.editingOffer();
    const request$: Observable<unknown> = target
      ? this.service.updateOffer(target.id, payload)
      : this.service.createOffer(payload);

    request$.subscribe({
      next: () => {
        this.formSaving.set(false);
        this.formModalOpen.set(false);
        this.loadOffers();
      },
      error: (err: unknown) => {
        this.formSaving.set(false);
        this.formError.set(
          this.service.extractErrorMessage(
            err,
            target ? "We couldn't update this offer. Please try again." : "We couldn't create this offer. Please try again."
          )
        );
      }
    });
  }

  protected openConfirmModal(offer: DiscountOfferAdminDto, mode: ConfirmMode) {
    this.confirmTarget.set(offer);
    this.confirmMode.set(mode);
    this.confirmError.set(null);
  }

  protected closeConfirmModal() {
    if (this.confirmSaving()) return;
    this.confirmTarget.set(null);
  }

  protected confirmAction() {
    const target = this.confirmTarget();
    if (!target || this.confirmSaving()) return;

    this.confirmSaving.set(true);
    this.confirmError.set(null);

    const mode = this.confirmMode();
    const request$: Observable<unknown> = mode === 'end'
      ? this.service.endOffer(target.id)
      : this.service.deleteOffer(target.id);

    request$.subscribe({
      next: () => {
        this.confirmSaving.set(false);
        this.confirmTarget.set(null);
        this.loadOffers();
      },
      error: (err: unknown) => {
        this.confirmSaving.set(false);
        this.confirmError.set(
          this.service.extractErrorMessage(
            err,
            mode === 'end'
              ? "We couldn't end this offer. Please try again."
              : "We couldn't delete this offer. Please try again."
          )
        );
      }
    });
  }
}
