import { CommonModule } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { AdminStaffService, StaffDto, StaffRoleOption } from './admin-staff.service';

type ConfirmActionType = 'reset-password' | 'deactivate' | 'activate' | 'delete';

@Component({
  selector: 'app-admin-staff',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './admin-staff.html',
  styleUrl: './admin-staff.css'
})
export class AdminStaff implements OnInit {
  private staffService = inject(AdminStaffService);
  private auth = inject(AuthService);

  // List state
  staffList = signal<StaffDto[]>([]);
  trainerProfileUserIds = signal<Set<string>>(new Set());
  loading = signal(true);
  listError = signal<string | null>(null);

  // Create modal
  createModalOpen = signal(false);
  createUserName = signal('');
  createFullName = signal('');
  createPhone = signal('');
  createTempPassword = signal('');
  showCreatePassword = signal(false);
  createPasswordCopied = signal(false);
  createRole = signal<StaffRoleOption>('Receptionist');
  createSaving = signal(false);
  createError = signal<string | null>(null);

  passwordValidationError = computed<string | null>(() => {
    const pw = this.createTempPassword();
    if (!pw) {
      return null;
    }
    if (pw.length < 8) {
      return 'At least 8 characters';
    }
    if (!/[A-Z]/.test(pw)) {
      return 'Add an uppercase letter';
    }
    if (!/[a-z]/.test(pw)) {
      return 'Add a lowercase letter';
    }
    if (!/[0-9]/.test(pw)) {
      return 'Add a number';
    }
    if (!/[^A-Za-z0-9]/.test(pw)) {
      return 'Add a symbol';
    }
    return null;
  });

  // One-time temporary password modal (used for both Create and Reset Password)
  tempPasswordModalOpen = signal(false);
  tempPasswordTitle = signal('');
  tempPasswordUserName = signal('');
  tempPasswordValue = signal<string | null>(null);
  tempPasswordCopied = signal(false);

  // Confirm action modal (reset-password, deactivate, activate, delete)
  confirmTarget = signal<StaffDto | null>(null);
  confirmAction = signal<ConfirmActionType>('deactivate');
  confirmSaving = signal(false);
  confirmError = signal<string | null>(null);

  ngOnInit() {
    this.loadStaff();
  }

  loadStaff() {
    this.loading.set(true);
    this.listError.set(null);

    this.staffService.listStaff().subscribe({
      next: items => {
        this.staffList.set(items);
        this.loading.set(false);
      },
      error: err => {
        this.listError.set(
          this.staffService.extractErrorMessage(err, "We couldn't load staff accounts. Please try again.")
        );
        this.loading.set(false);
      }
    });

    this.staffService.listTrainerProfiles().subscribe({
      next: profiles => {
        this.trainerProfileUserIds.set(new Set(profiles.map(p => p.userId)));
      },
      error: () => {
        // Non-blocking: if trainer profiles fail to load, keep empty set
      }
    });
  }

  isSelf(staff: StaffDto): boolean {
    const currentUserName = this.auth.user()?.userName;
    return !!currentUserName && currentUserName.toLowerCase() === staff.userName.toLowerCase();
  }

  needsTrainerProfile(staff: StaffDto): boolean {
    return staff.role === 'Trainer' && !this.trainerProfileUserIds().has(staff.id);
  }

  openCreateModal() {
    this.createUserName.set('');
    this.createFullName.set('');
    this.createPhone.set('');
    this.createTempPassword.set('');
    this.showCreatePassword.set(false);
    this.createPasswordCopied.set(false);
    this.createRole.set('Receptionist');
    this.createError.set(null);
    this.createModalOpen.set(true);
  }

  closeCreateModal() {
    if (this.createSaving()) {
      return;
    }
    this.createTempPassword.set('');
    this.showCreatePassword.set(false);
    this.createPasswordCopied.set(false);
    this.createModalOpen.set(false);
  }

  onCreatePasswordInput(value: string) {
    this.createTempPassword.set(value);
    this.createPasswordCopied.set(false);
  }

  toggleShowCreatePassword() {
    this.showCreatePassword.update(v => !v);
  }

  generateTempPassword() {
    const upper = 'ABCDEFGHJKLMNPQRSTUVWXYZ';
    const lower = 'abcdefghijkmnopqrstuvwxyz';
    const digits = '23456789';
    const symbols = '!@#$%^&*-_=+?';
    const all = upper + lower + digits + symbols;

    const pick = (chars: string) => {
      const buf = new Uint32Array(1);
      crypto.getRandomValues(buf);
      return chars[buf[0] % chars.length];
    };

    const chars = [pick(upper), pick(lower), pick(digits), pick(symbols)];
    for (let i = chars.length; i < 12; i++) {
      chars.push(pick(all));
    }

    for (let i = chars.length - 1; i > 0; i--) {
      const buf = new Uint32Array(1);
      crypto.getRandomValues(buf);
      const j = buf[0] % (i + 1);
      [chars[i], chars[j]] = [chars[j], chars[i]];
    }

    this.createTempPassword.set(chars.join(''));
    this.showCreatePassword.set(true);
    this.createPasswordCopied.set(false);
  }

  copyCreateTempPassword() {
    const value = this.createTempPassword();
    if (!value || typeof navigator === 'undefined' || !navigator.clipboard) {
      return;
    }
    navigator.clipboard.writeText(value).then(() => {
      this.createPasswordCopied.set(true);
    });
  }

  submitCreate() {
    if (this.createSaving()) {
      return;
    }

    const userName = this.createUserName().trim();
    const fullName = this.createFullName().trim();
    const phone = this.createPhone().trim();
    const temporaryPassword = this.createTempPassword();
    const role = this.createRole();

    if (!userName || !fullName || !phone || !temporaryPassword) {
      this.createError.set('Please fill in all required fields.');
      return;
    }

    if (this.passwordValidationError()) {
      this.createError.set(this.passwordValidationError());
      return;
    }

    this.createSaving.set(true);
    this.createError.set(null);

    this.staffService
      .createStaff({ userName, fullName, phone, temporaryPassword, role })
      .subscribe({
        next: created => {
          this.createSaving.set(false);
          this.createModalOpen.set(false);
          this.createTempPassword.set('');
          this.loadStaff();
          this.showTempPasswordOnce(
            'Staff account created',
            created.userName,
            temporaryPassword
          );
        },
        error: err => {
          this.createSaving.set(false);
          this.createError.set(
            this.staffService.extractErrorMessage(err, "We couldn't create the staff account.")
          );
        }
      });
  }

  openConfirm(staff: StaffDto, action: ConfirmActionType) {
    this.confirmTarget.set(staff);
    this.confirmAction.set(action);
    this.confirmError.set(null);
  }

  closeConfirm() {
    if (this.confirmSaving()) {
      return;
    }
    this.confirmTarget.set(null);
    this.confirmError.set(null);
  }

  confirmActionTitle(): string {
    switch (this.confirmAction()) {
      case 'reset-password':
        return 'Reset password';
      case 'deactivate':
        return 'Deactivate account';
      case 'activate':
        return 'Reactivate account';
      case 'delete':
        return 'Delete account';
    }
  }

  confirmActionMessage(): string {
    const target = this.confirmTarget();
    if (!target) {
      return '';
    }
    switch (this.confirmAction()) {
      case 'reset-password':
        return `Generate a new temporary password for ${target.fullName} (@${target.userName})? They will be required to change it on next login.`;
      case 'deactivate':
        return `Deactivate ${target.fullName} (@${target.userName})? They will no longer be able to sign in.`;
      case 'activate':
        return `Reactivate ${target.fullName} (@${target.userName}) so they can sign in again?`;
      case 'delete':
        return `Permanently delete ${target.fullName} (@${target.userName})? This cannot be undone.`;
    }
  }

  executeConfirm() {
    const target = this.confirmTarget();
    if (!target || this.confirmSaving()) {
      return;
    }

    this.confirmSaving.set(true);
    this.confirmError.set(null);

    const action = this.confirmAction();

    if (action === 'reset-password') {
      this.staffService.resetPassword(target.id).subscribe({
        next: res => {
          this.confirmSaving.set(false);
          this.confirmTarget.set(null);
          this.loadStaff();
          this.showTempPasswordOnce(
            'Temporary password reset',
            res.userName,
            res.temporaryPassword
          );
        },
        error: err => {
          this.confirmSaving.set(false);
          this.confirmError.set(
            this.staffService.extractErrorMessage(err, "We couldn't reset the password.")
          );
        }
      });
      return;
    }

    const request$ =
      action === 'deactivate'
        ? this.staffService.deactivateStaff(target.id)
        : action === 'activate'
          ? this.staffService.activateStaff(target.id)
          : this.staffService.deleteStaff(target.id);

    request$.subscribe({
      next: () => {
        this.confirmSaving.set(false);
        this.confirmTarget.set(null);
        this.loadStaff();
      },
      error: err => {
        this.confirmSaving.set(false);
        this.confirmError.set(
          this.staffService.extractErrorMessage(err, 'The action could not be completed.')
        );
      }
    });
  }

  private showTempPasswordOnce(title: string, userName: string, password: string) {
    this.tempPasswordTitle.set(title);
    this.tempPasswordUserName.set(userName);
    this.tempPasswordValue.set(password);
    this.tempPasswordCopied.set(false);
    this.tempPasswordModalOpen.set(true);
  }

  copyTempPassword() {
    const value = this.tempPasswordValue();
    if (!value || typeof navigator === 'undefined' || !navigator.clipboard) {
      return;
    }
    navigator.clipboard.writeText(value).then(() => {
      this.tempPasswordCopied.set(true);
    });
  }

  closeTempPasswordModal() {
    this.tempPasswordValue.set(null);
    this.tempPasswordUserName.set('');
    this.tempPasswordTitle.set('');
    this.tempPasswordCopied.set(false);
    this.tempPasswordModalOpen.set(false);
  }
}
