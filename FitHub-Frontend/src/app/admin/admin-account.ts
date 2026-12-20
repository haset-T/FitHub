import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { AccountProfileDto, AdminAccountService } from './admin-account.service';

@Component({
  selector: 'app-admin-account',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './admin-account.html',
  styleUrl: './admin-account.css'
})
export class AdminAccount implements OnInit, OnDestroy {
  private readonly service = inject(AdminAccountService);
  private profileTimer: ReturnType<typeof setTimeout> | null = null;
  private passwordTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);
  protected readonly profile = signal<AccountProfileDto | null>(null);

  // Profile form
  protected readonly fullNameInput = signal('');
  protected readonly savingProfile = signal(false);
  protected readonly profileSuccess = signal<string | null>(null);
  protected readonly profileError = signal<string | null>(null);
  protected readonly profileFieldError = signal<string | null>(null);

  protected readonly nameError = computed<string | null>(() => {
    const trimmed = this.fullNameInput().trim();
    if (!trimmed) return 'Full name is required.';
    if (trimmed.length > 100) return 'Full name must be at most 100 characters.';
    return null;
  });

  protected readonly isNameDirty = computed(() => {
    const p = this.profile();
    if (!p) return false;
    return this.fullNameInput().trim() !== p.fullName.trim();
  });

  protected readonly canSaveProfile = computed(
    () => !this.savingProfile() && this.isNameDirty() && !this.nameError()
  );

  // Change password form
  protected readonly currentPassword = signal('');
  protected readonly newPassword = signal('');
  protected readonly confirmPassword = signal('');
  protected readonly showCurrent = signal(false);
  protected readonly showNew = signal(false);
  protected readonly showConfirm = signal(false);

  protected readonly savingPassword = signal(false);
  protected readonly passwordSuccess = signal<string | null>(null);
  protected readonly passwordError = signal<string | null>(null);
  protected readonly passwordFieldErrors = signal<Record<string, string>>({});

  protected readonly ruleLength = computed(() => this.newPassword().length >= 8);
  protected readonly ruleUpper = computed(() => /[A-Z]/.test(this.newPassword()));
  protected readonly ruleLower = computed(() => /[a-z]/.test(this.newPassword()));
  protected readonly ruleDigit = computed(() => /\d/.test(this.newPassword()));
  protected readonly ruleSymbol = computed(() => /[^A-Za-z0-9]/.test(this.newPassword()));
  protected readonly ruleDifferent = computed(
    () => this.newPassword().length > 0 && this.newPassword() !== this.currentPassword()
  );
  protected readonly ruleMatch = computed(
    () => this.confirmPassword().length > 0 && this.newPassword() === this.confirmPassword()
  );

  protected readonly avatarInitial = computed(() => {
    const p = this.profile();
    const source = (p?.fullName?.trim() || p?.userName?.trim() || 'A');
    return source.charAt(0).toUpperCase();
  });

  protected readonly strengthSegments = computed(() => {
    const pw = this.newPassword();
    if (!pw) return 0;
    const baseMet =
      (this.ruleLength() ? 1 : 0) +
      (this.ruleUpper() ? 1 : 0) +
      (this.ruleLower() ? 1 : 0) +
      (this.ruleDigit() ? 1 : 0) +
      (this.ruleSymbol() ? 1 : 0);
    if (!this.ruleLength()) return 1;
    if (baseMet <= 2) return 1;
    if (baseMet === 3) return 2;
    if (baseMet === 4) return 3;
    return 4;
  });

  protected readonly strengthLabel = computed(() => {
    const pw = this.newPassword();
    if (!pw) return '';
    if (!this.ruleLength()) return 'Too short';
    switch (this.strengthSegments()) {
      case 1: return 'Weak';
      case 2: return 'Fair';
      case 3: return 'Good';
      default: return 'Strong';
    }
  });

  protected readonly canSavePassword = computed(
    () =>
      !this.savingPassword() &&
      this.currentPassword().length > 0 &&
      this.ruleLength() &&
      this.ruleUpper() &&
      this.ruleLower() &&
      this.ruleDigit() &&
      this.ruleSymbol() &&
      this.ruleDifferent() &&
      this.ruleMatch()
  );

  ngOnInit() {
    this.loadProfile();
  }

  ngOnDestroy() {
    if (this.profileTimer) clearTimeout(this.profileTimer);
    if (this.passwordTimer) clearTimeout(this.passwordTimer);
  }

  protected loadProfile() {
    this.loading.set(true);
    this.loadError.set(null);

    this.service.getMe().subscribe({
      next: profile => {
        this.profile.set(profile);
        this.fullNameInput.set(profile.fullName);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        const parsed = this.service.parseError(err, "We couldn't load your account. Please try again.");
        this.loadError.set(parsed.message);
        this.loading.set(false);
      }
    });
  }

  protected saveProfile() {
    if (!this.canSaveProfile()) return;

    this.savingProfile.set(true);
    this.profileError.set(null);
    this.profileFieldError.set(null);

    this.service.updateProfile(this.fullNameInput().trim()).subscribe({
      next: updated => {
        this.profile.set(updated);
        this.fullNameInput.set(updated.fullName);
        this.savingProfile.set(false);
        this.showProfileSuccess('Profile name updated.');
      },
      error: (err: unknown) => {
        const parsed = this.service.parseError(err, "We couldn't update your name. Please try again.");
        this.savingProfile.set(false);
        this.profileError.set(parsed.message);
        if (parsed.fieldErrors['fullName']) {
          this.profileFieldError.set(parsed.fieldErrors['fullName']);
        }
      }
    });
  }

  protected savePassword() {
    if (!this.canSavePassword()) return;

    const payload = {
      currentPassword: this.currentPassword(),
      newPassword: this.newPassword(),
      confirmPassword: this.confirmPassword()
    };

    this.savingPassword.set(true);
    this.passwordError.set(null);
    this.passwordFieldErrors.set({});

    this.service.changePassword(payload).subscribe({
      next: res => {
        this.clearPasswordFields();
        this.savingPassword.set(false);
        this.showPasswordSuccess(res.message || 'Your password has been changed.');
      },
      error: (err: unknown) => {
        const parsed = this.service.parseError(err, "We couldn't change your password. Please try again.");
        this.clearPasswordFields();
        this.savingPassword.set(false);
        this.passwordError.set(parsed.message);
        this.passwordFieldErrors.set(parsed.fieldErrors);
      }
    });
  }

  private clearPasswordFields() {
    this.currentPassword.set('');
    this.newPassword.set('');
    this.confirmPassword.set('');
    this.showCurrent.set(false);
    this.showNew.set(false);
    this.showConfirm.set(false);
  }

  private showProfileSuccess(message: string) {
    if (this.profileTimer) clearTimeout(this.profileTimer);
    this.profileSuccess.set(message);
    this.profileTimer = setTimeout(() => {
      this.profileSuccess.set(null);
      this.profileTimer = null;
    }, 4000);
  }

  private showPasswordSuccess(message: string) {
    if (this.passwordTimer) clearTimeout(this.passwordTimer);
    this.passwordSuccess.set(message);
    this.passwordTimer = setTimeout(() => {
      this.passwordSuccess.set(null);
      this.passwordTimer = null;
    }, 5000);
  }
}
