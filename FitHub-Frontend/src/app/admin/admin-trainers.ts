import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import {
  AdminTrainerDto,
  AdminTrainersService,
  DayOfWeekName,
  TrainerGender,
  TrainerShiftInput
} from './admin-trainers.service';

const DAYS_OF_WEEK: DayOfWeekName[] = [
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
  'Sunday'
];

@Component({
  selector: 'app-admin-trainers',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './admin-trainers.html',
  styleUrl: './admin-trainers.css'
})
export class AdminTrainers implements OnInit {
  private trainersService = inject(AdminTrainersService);

  readonly daysOfWeek = DAYS_OF_WEEK;

  // List state
  trainers = signal<AdminTrainerDto[]>([]);
  loading = signal(true);
  listError = signal<string | null>(null);
  pendingPhotosOnly = signal(false);

  filteredTrainers = computed(() => {
    const list = this.trainers();
    return this.pendingPhotosOnly()
      ? list.filter(t => !!t.hasPendingPhoto || !!t.hasPendingFitnessPhoto)
      : list;
  });

  // Photo review modal state
  reviewTrainer = signal<AdminTrainerDto | null>(null);
  photoReviewBusy = signal<'profile' | 'fitness' | null>(null);
  photoReviewError = signal<string | null>(null);
  private photoPreviewVersion = signal(Date.now());

  // Monthly fee state
  feeLoading = signal(true);
  feeNotSet = signal(false);
  currentFee = signal<number | null>(null);
  feeInput = signal<string>('');
  feeSaving = signal(false);
  feeError = signal<string | null>(null);
  feeSuccess = signal<string | null>(null);

  // Create trainer modal (2-step)
  createModalOpen = signal(false);
  createStep = signal<'staff' | 'profile'>('staff');
  createdUserId = signal<string | null>(null);
  createdStaffName = signal<string>('');
  tempPasswordShownOnce = signal<string | null>(null);
  passwordCopied = signal(false);

  // Step A: staff form
  staffUserName = signal('');
  staffFullName = signal('');
  staffPhone = signal('');
  staffTempPassword = signal('');
  staffSaving = signal(false);
  staffError = signal<string | null>(null);

  // Step B / Edit profile form
  profileGender = signal<TrainerGender>('Male');
  profileExperience = signal<number>(0);
  profileCertification = signal('');
  profileBio = signal('');
  profilePhotoUrl = signal('');
  profileSaving = signal(false);
  profileError = signal<string | null>(null);

  // Edit trainer modal
  editingTrainer = signal<AdminTrainerDto | null>(null);

  // Shifts modal
  shiftsTrainer = signal<AdminTrainerDto | null>(null);
  shiftsDraft = signal<TrainerShiftInput[]>([]);
  newShiftDay = signal<DayOfWeekName>('Monday');
  newShiftStart = signal('09:00');
  newShiftEnd = signal('17:00');
  shiftsSaving = signal(false);
  shiftsError = signal<string | null>(null);

  // Confirm deactivate / reactivate modal
  confirmTarget = signal<AdminTrainerDto | null>(null);
  confirmAction = signal<'deactivate' | 'reactivate'>('deactivate');
  confirmSaving = signal(false);
  confirmError = signal<string | null>(null);

  ngOnInit() {
    this.loadTrainers();
    this.loadFee();
  }

  hasPendingPhotos(trainer: AdminTrainerDto): boolean {
    return !!trainer.hasPendingPhoto || !!trainer.hasPendingFitnessPhoto;
  }

  pendingPhotoUrl(trainerId: number, kind: 'profile' | 'fitness'): string {
    return `/api/trainers/${trainerId}/photo/${kind}/pending?v=${this.photoPreviewVersion()}`;
  }

  openPhotoReviewModal(trainer: AdminTrainerDto) {
    this.photoPreviewVersion.set(Date.now());
    this.photoReviewError.set(null);
    this.reviewTrainer.set(trainer);
  }

  closePhotoReviewModal() {
    this.reviewTrainer.set(null);
    this.photoReviewError.set(null);
  }

  approveTrainerPhoto(kind: 'profile' | 'fitness') {
    const trainer = this.reviewTrainer();
    if (!trainer || this.photoReviewBusy()) return;

    this.photoReviewBusy.set(kind);
    this.photoReviewError.set(null);
    this.trainersService.approvePhoto(trainer.id, kind).subscribe({
      next: res => {
        this.photoReviewBusy.set(null);
        this.trainers.update(list =>
          list.map(t =>
            t.id === trainer.id
              ? kind === 'fitness'
                ? { ...t, fitnessPhotoUrl: res.url, hasPendingFitnessPhoto: false }
                : { ...t, photoUrl: res.url, hasPendingPhoto: false }
              : t
          )
        );
        const updated = this.trainers().find(t => t.id === trainer.id) ?? null;
        this.reviewTrainer.set(updated && this.hasPendingPhotos(updated) ? updated : null);
      },
      error: (err: HttpErrorResponse) => {
        this.photoReviewBusy.set(null);
        this.photoReviewError.set(err.error?.detail ?? "We couldn't approve this photo.");
      }
    });
  }

  rejectTrainerPhoto(kind: 'profile' | 'fitness') {
    const trainer = this.reviewTrainer();
    if (!trainer || this.photoReviewBusy()) return;

    const label = kind === 'fitness' ? 'fitness photo' : 'profile photo';
    if (!window.confirm(`Reject ${trainer.fullName}'s pending ${label}?`)) {
      return;
    }

    this.photoReviewBusy.set(kind);
    this.photoReviewError.set(null);
    this.trainersService.rejectPhoto(trainer.id, kind).subscribe({
      next: () => {
        this.photoReviewBusy.set(null);
        this.trainers.update(list =>
          list.map(t =>
            t.id === trainer.id
              ? kind === 'fitness'
                ? { ...t, hasPendingFitnessPhoto: false }
                : { ...t, hasPendingPhoto: false }
              : t
          )
        );
        const updated = this.trainers().find(t => t.id === trainer.id) ?? null;
        this.reviewTrainer.set(updated && this.hasPendingPhotos(updated) ? updated : null);
      },
      error: (err: HttpErrorResponse) => {
        this.photoReviewBusy.set(null);
        this.photoReviewError.set(err.error?.detail ?? "We couldn't reject this photo.");
      }
    });
  }

  loadTrainers() {
    this.loading.set(true);
    this.listError.set(null);
    this.trainersService.listTrainers().subscribe({
      next: items => {
        this.trainers.set(items);
        this.loading.set(false);
      },
      error: err => {
        this.listError.set(
          this.trainersService.extractErrorMessage(err, 'Could not load trainers.')
        );
        this.loading.set(false);
      }
    });
  }

  loadFee() {
    this.feeLoading.set(true);
    this.feeError.set(null);
    this.trainersService.getFee().subscribe({
      next: dto => {
        this.currentFee.set(dto.price);
        this.feeInput.set(String(dto.price));
        this.feeNotSet.set(false);
        this.feeLoading.set(false);
      },
      error: err => {
        if (err instanceof HttpErrorResponse && err.status === 404) {
          this.currentFee.set(null);
          this.feeNotSet.set(true);
          this.feeInput.set('');
        } else {
          this.feeError.set(
            this.trainersService.extractErrorMessage(err, 'Could not load monthly trainer fee.')
          );
        }
        this.feeLoading.set(false);
      }
    });
  }

  saveFee() {
    if (this.feeSaving()) return;
    this.feeError.set(null);
    this.feeSuccess.set(null);

    const raw = this.feeInput().trim();
    const parsed = Number(raw);
    if (!raw || !Number.isFinite(parsed) || parsed <= 0 || Math.round(parsed * 100) !== parsed * 100) {
      this.feeError.set('Monthly fee must be greater than 0 with at most 2 decimal places.');
      return;
    }

    this.feeSaving.set(true);
    this.trainersService.setFee(parsed).subscribe({
      next: dto => {
        this.currentFee.set(dto.price);
        this.feeInput.set(String(dto.price));
        this.feeNotSet.set(false);
        this.feeSaving.set(false);
        this.feeSuccess.set('Monthly trainer fee updated.');
      },
      error: err => {
        this.feeError.set(
          this.trainersService.extractErrorMessage(err, 'Could not update monthly trainer fee.')
        );
        this.feeSaving.set(false);
      }
    });
  }

  // Create Trainer (2-step)
  openCreateModal() {
    this.createStep.set('staff');
    this.createdUserId.set(null);
    this.createdStaffName.set('');
    this.tempPasswordShownOnce.set(null);
    this.passwordCopied.set(false);

    this.staffUserName.set('');
    this.staffFullName.set('');
    this.staffPhone.set('');
    this.staffTempPassword.set('');
    this.staffError.set(null);

    this.resetProfileForm();
    this.createModalOpen.set(true);
  }

  closeCreateModal() {
    if (this.staffSaving() || this.profileSaving()) return;
    this.createModalOpen.set(false);
    this.tempPasswordShownOnce.set(null);
  }

  submitStaffStep() {
    if (this.staffSaving()) return;
    this.staffError.set(null);

    const userName = this.staffUserName().trim();
    const fullName = this.staffFullName().trim();
    const phone = this.staffPhone().trim();
    const temporaryPassword = this.staffTempPassword();

    if (!userName || !fullName || !phone || !temporaryPassword) {
      this.staffError.set('Please fill in all staff account fields.');
      return;
    }

    this.staffSaving.set(true);
    this.trainersService
      .createTrainerStaff({
        userName,
        fullName,
        phone,
        temporaryPassword,
        role: 'Trainer'
      })
      .subscribe({
        next: staff => {
          this.staffSaving.set(false);
          this.createdUserId.set(staff.id);
          this.createdStaffName.set(staff.fullName);
          this.tempPasswordShownOnce.set(temporaryPassword);
          this.staffTempPassword.set('');
          this.createStep.set('profile');
        },
        error: err => {
          this.staffError.set(
            this.trainersService.extractErrorMessage(err, 'Could not create trainer staff account.')
          );
          this.staffSaving.set(false);
        }
      });
  }

  copyTempPassword() {
    const pw = this.tempPasswordShownOnce();
    if (!pw || typeof navigator === 'undefined' || !navigator.clipboard) return;
    navigator.clipboard.writeText(pw).then(() => {
      this.passwordCopied.set(true);
    });
  }

  submitCreateProfileStep() {
    if (this.profileSaving()) return;
    const userId = this.createdUserId();
    if (!userId) return;

    const validationError = this.validateProfileForm();
    if (validationError) {
      this.profileError.set(validationError);
      return;
    }

    this.profileSaving.set(true);
    this.profileError.set(null);

    const photo = this.profilePhotoUrl().trim();
    this.trainersService
      .createTrainerProfile({
        userId,
        gender: this.profileGender(),
        yearsOfExperience: Number(this.profileExperience()),
        certification: this.profileCertification().trim(),
        bio: this.profileBio().trim(),
        photoUrl: photo ? photo : null
      })
      .subscribe({
        next: () => {
          this.profileSaving.set(false);
          this.createModalOpen.set(false);
          this.tempPasswordShownOnce.set(null);
          this.loadTrainers();
        },
        error: err => {
          this.profileError.set(
            this.trainersService.extractErrorMessage(err, 'Could not create trainer profile.')
          );
          this.profileSaving.set(false);
        }
      });
  }

  // Edit Trainer Profile
  openEditModal(trainer: AdminTrainerDto) {
    this.editingTrainer.set(trainer);
    this.profileGender.set(trainer.gender);
    this.profileExperience.set(trainer.yearsOfExperience);
    this.profileCertification.set(trainer.certification);
    this.profileBio.set(trainer.bio);
    this.profilePhotoUrl.set(trainer.photoUrl ?? '');
    this.profileError.set(null);
  }

  closeEditModal() {
    if (this.profileSaving()) return;
    this.editingTrainer.set(null);
  }

  submitEditProfile() {
    if (this.profileSaving()) return;
    const trainer = this.editingTrainer();
    if (!trainer) return;

    const validationError = this.validateProfileForm();
    if (validationError) {
      this.profileError.set(validationError);
      return;
    }

    this.profileSaving.set(true);
    this.profileError.set(null);

    const photo = this.profilePhotoUrl().trim();
    this.trainersService
      .updateTrainerProfile(trainer.id, {
        gender: this.profileGender(),
        yearsOfExperience: Number(this.profileExperience()),
        certification: this.profileCertification().trim(),
        bio: this.profileBio().trim(),
        photoUrl: photo ? photo : null
      })
      .subscribe({
        next: () => {
          this.profileSaving.set(false);
          this.editingTrainer.set(null);
          this.loadTrainers();
        },
        error: err => {
          this.profileError.set(
            this.trainersService.extractErrorMessage(err, 'Could not update trainer profile.')
          );
          this.profileSaving.set(false);
        }
      });
  }

  // Shifts Management
  openShiftsModal(trainer: AdminTrainerDto) {
    this.shiftsTrainer.set(trainer);
    this.shiftsDraft.set(
      trainer.shifts.map(s => ({
        dayOfWeek: s.dayOfWeek,
        startTime: this.ensureTimeWithSeconds(s.startTime),
        endTime: this.ensureTimeWithSeconds(s.endTime)
      }))
    );
    this.newShiftDay.set('Monday');
    this.newShiftStart.set('09:00');
    this.newShiftEnd.set('17:00');
    this.shiftsError.set(null);
  }

  closeShiftsModal() {
    if (this.shiftsSaving()) return;
    this.shiftsTrainer.set(null);
  }

  addShift() {
    this.shiftsError.set(null);
    const day = this.newShiftDay();
    const start = this.ensureTimeWithSeconds(this.newShiftStart());
    const end = this.ensureTimeWithSeconds(this.newShiftEnd());

    if (!start || !end) {
      this.shiftsError.set('Please enter both start and end times.');
      return;
    }

    if (end <= start) {
      this.shiftsError.set('Shift end time must be after start time.');
      return;
    }

    const sameDay = this.shiftsDraft().filter(s => s.dayOfWeek === day);
    const overlaps = sameDay.some(s => start < s.endTime && end > s.startTime);
    if (overlaps) {
      this.shiftsError.set(`Shifts on ${day} cannot overlap.`);
      return;
    }

    this.shiftsDraft.update(list => [...list, { dayOfWeek: day, startTime: start, endTime: end }]);
  }

  removeShift(index: number) {
    this.shiftsError.set(null);
    this.shiftsDraft.update(list => list.filter((_, i) => i !== index));
  }

  saveShifts() {
    if (this.shiftsSaving()) return;
    const trainer = this.shiftsTrainer();
    if (!trainer) return;

    this.shiftsSaving.set(true);
    this.shiftsError.set(null);

    this.trainersService.setShifts(trainer.id, this.shiftsDraft()).subscribe({
      next: () => {
        this.shiftsSaving.set(false);
        this.shiftsTrainer.set(null);
        this.loadTrainers();
      },
      error: err => {
        this.shiftsError.set(
          this.trainersService.extractErrorMessage(err, 'Could not save shifts.')
        );
        this.shiftsSaving.set(false);
      }
    });
  }

  // Deactivate / Reactivate
  openConfirmModal(trainer: AdminTrainerDto, action: 'deactivate' | 'reactivate') {
    this.confirmTarget.set(trainer);
    this.confirmAction.set(action);
    this.confirmError.set(null);
  }

  closeConfirmModal() {
    if (this.confirmSaving()) return;
    this.confirmTarget.set(null);
  }

  executeConfirmAction() {
    if (this.confirmSaving()) return;
    const trainer = this.confirmTarget();
    if (!trainer) return;

    this.confirmSaving.set(true);
    this.confirmError.set(null);

    const request$ =
      this.confirmAction() === 'deactivate'
        ? this.trainersService.deactivateTrainer(trainer.id, trainer.userId)
        : this.trainersService.reactivateTrainer(trainer.id, trainer.userId);

    request$.subscribe({
      next: () => {
        this.confirmSaving.set(false);
        this.confirmTarget.set(null);
        this.loadTrainers();
      },
      error: err => {
        this.confirmError.set(
          this.trainersService.extractErrorMessage(
            err,
            `Could not ${this.confirmAction()} trainer.`
          )
        );
        this.confirmSaving.set(false);
      }
    });
  }

  isTrainerFullyActive(trainer: AdminTrainerDto): boolean {
    return trainer.isActive && trainer.staffAccountActive;
  }

  formatTimeShort(time: string): string {
    return time.length >= 5 ? time.slice(0, 5) : time;
  }

  private resetProfileForm() {
    this.profileGender.set('Male');
    this.profileExperience.set(0);
    this.profileCertification.set('');
    this.profileBio.set('');
    this.profilePhotoUrl.set('');
    this.profileError.set(null);
  }

  private validateProfileForm(): string | null {
    const exp = Number(this.profileExperience());
    if (!Number.isInteger(exp) || exp < 0 || exp > 60) {
      return 'Years of experience must be between 0 and 60.';
    }
    if (!this.profileCertification().trim()) {
      return 'Certification is required.';
    }
    if (!this.profileBio().trim()) {
      return 'Bio is required.';
    }
    const photo = this.profilePhotoUrl().trim();
    if (photo && !/^https?:\/\//i.test(photo)) {
      return 'Photo URL must be empty or start with http:// or https://.';
    }
    return null;
  }

  private ensureTimeWithSeconds(value: string): string {
    const trimmed = value.trim();
    if (!trimmed) return '';
    return trimmed.length === 5 ? `${trimmed}:00` : trimmed;
  }
}
