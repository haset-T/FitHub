import { Component, HostListener, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import {
  AdminPolicySettingsService,
  PolicySettingGroupMetaDto,
  PolicySettingsResponseDto
} from './admin-policy-settings.service';

export type FieldInputType = 'text' | 'textarea' | 'number' | 'checkbox' | 'select';

export interface PolicyFieldOption {
  value: string;
  label: string;
}

export interface PolicyFieldConfig {
  key: string;
  label: string;
  type: FieldInputType;
  helpText?: string;
  maxLength?: number;
  min?: number;
  max?: number;
  options?: PolicyFieldOption[];
}

export interface PolicyGroupConfig {
  groupKey: string;
  title: string;
  description: string;
  fields: PolicyFieldConfig[];
}

export const POLICY_GROUPS: PolicyGroupConfig[] = [
  {
    groupKey: 'gym_info',
    title: 'Gym information',
    description: 'Public details about the gym shown on the website once connected.',
    fields: [
      { key: 'gym.name', label: 'Gym name', type: 'text', maxLength: 100 },
      { key: 'gym.phone', label: 'Phone', type: 'text', maxLength: 30 },
      { key: 'gym.address', label: 'Address', type: 'text', maxLength: 200 },
      {
        key: 'gym.opening_hours',
        label: 'Opening hours',
        type: 'textarea',
        maxLength: 300,
        helpText: 'Example: Mon–Sat 06:00–21:00, Sun 08:00–18:00'
      }
    ]
  },
  {
    groupKey: 'membership_rules',
    title: 'Membership rules',
    description: 'Windows and expiry behavior for customer memberships.',
    fields: [
      {
        key: 'membership.expiring_soon_days',
        label: 'Expiring soon window (days)',
        type: 'number',
        min: 1,
        max: 90,
        helpText: 'Controls the expiring soon number on the dashboards and reports. No reminder messages are sent.'
      },
      {
        key: 'membership.grace_days',
        label: 'Grace days after expiry',
        type: 'number',
        min: 0,
        max: 30,
        helpText: 'Number of extra days after the end date before a membership is marked expired.'
      }
    ]
  },
  {
    groupKey: 'daily_pass_rules',
    title: 'Daily pass rules',
    description: 'Booking rules for single-day passes. Price is managed on the Daily Price page.',
    fields: [
      {
        key: 'daily_pass.max_days_ahead',
        label: 'Daily pass max days ahead',
        type: 'number',
        min: 0,
        max: 30,
        helpText: 'How many days after today a customer can buy a daily pass for.'
      }
    ]
  },
  {
    groupKey: 'payment_methods',
    title: 'Payment methods',
    description: 'Turn payment methods on or off and set public bank transfer instructions.',
    fields: [
      { key: 'payment.cash_enabled', label: 'Cash payments enabled', type: 'checkbox' },
      { key: 'payment.bank_transfer_enabled', label: 'Bank transfer enabled', type: 'checkbox' },
      { key: 'payment.chapa_enabled', label: 'Chapa online payments enabled', type: 'checkbox' },
      {
        key: 'payment.bank_transfer_instructions',
        label: 'Bank transfer instructions',
        type: 'textarea',
        maxLength: 500,
        helpText: 'Public info only (bank name, account name, account number). Never store secrets or API keys.'
      }
    ]
  },
  {
    groupKey: 'freeze_policy',
    title: 'Freeze policy',
    description: 'Not active yet, will apply when freezing is built.',
    fields: [
      { key: 'freeze.allowed', label: 'Freezing allowed', type: 'checkbox' },
      {
        key: 'freeze.max_days_per_membership',
        label: 'Maximum freeze days per membership',
        type: 'number',
        min: 1,
        max: 180
      },
      {
        key: 'freeze.min_days',
        label: 'Minimum freeze length (days)',
        type: 'number',
        min: 1,
        max: 90
      },
      {
        key: 'freeze.max_count_per_membership',
        label: 'Maximum number of freezes per membership',
        type: 'number',
        min: 0,
        max: 12
      },
      {
        key: 'freeze.extend_end_date',
        label: 'End date moves forward by frozen days',
        type: 'checkbox'
      },
      {
        key: 'freeze.allowed_roles',
        label: 'Who can freeze',
        type: 'select',
        options: [
          { value: 'admin', label: 'Admin only' },
          { value: 'admin_and_receptionist', label: 'Admin and Receptionist' }
        ]
      }
    ]
  }
];

@Component({
  selector: 'app-admin-policy-settings',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './admin-policy-settings.html',
  styleUrl: './admin-policy-settings.css'
})
export class AdminPolicySettings implements OnInit, OnDestroy {
  private readonly service = inject(AdminPolicySettingsService);
  private readonly successTimers = new Map<string, ReturnType<typeof setTimeout>>();

  protected readonly groups = POLICY_GROUPS;
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  protected readonly savedValues = signal<Record<string, string>>({});
  protected readonly formValues = signal<Record<string, string>>({});
  protected readonly activeFlags = signal<Record<string, boolean>>({});
  protected readonly groupMeta = signal<Record<string, PolicySettingGroupMetaDto>>({});

  protected readonly savingGroup = signal<string | null>(null);
  protected readonly groupSuccess = signal<Record<string, string>>({});
  protected readonly groupError = signal<Record<string, string>>({});
  protected readonly fieldErrors = signal<Record<string, string>>({});

  protected readonly hasAnyUnsaved = computed(() =>
    this.groups.some(g => this.isGroupDirty(g))
  );

  ngOnInit() {
    this.loadSettings();
  }

  ngOnDestroy() {
    for (const timer of this.successTimers.values()) {
      clearTimeout(timer);
    }
    this.successTimers.clear();
  }

  @HostListener('window:beforeunload', ['$event'])
  onBeforeUnload(event: BeforeUnloadEvent) {
    if (this.hasAnyUnsaved()) {
      event.preventDefault();
      event.returnValue = '';
    }
  }

  protected loadSettings() {
    this.loading.set(true);
    this.loadError.set(null);

    this.service.getSettings().subscribe({
      next: res => {
        this.applyResponse(res);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        const parsed = this.service.parseError(err, "We couldn't load policy settings. Please try again.");
        this.loadError.set(parsed.message);
        this.loading.set(false);
      }
    });
  }

  protected isGroupDirty(group: PolicyGroupConfig): boolean {
    const saved = this.savedValues();
    const form = this.formValues();
    return group.fields.some(f => (form[f.key] ?? '') !== (saved[f.key] ?? ''));
  }

  protected isFieldActive(key: string): boolean {
    return this.activeFlags()[key] === true;
  }

  protected getValue(key: string): string {
    return this.formValues()[key] ?? '';
  }

  protected getBool(key: string): boolean {
    return this.getValue(key) === 'true';
  }

  protected setValue(key: string, value: string | number | null | undefined) {
    const str = value === null || value === undefined ? '' : String(value);
    this.formValues.update(prev => ({ ...prev, [key]: str }));
    this.clearFieldError(key);
  }

  protected setBool(key: string, checked: boolean) {
    this.formValues.update(prev => ({ ...prev, [key]: checked ? 'true' : 'false' }));
    this.clearFieldError(key);
  }

  protected getFieldError(key: string): string | null {
    return this.fieldErrors()[key] ?? null;
  }

  protected getGroupMeta(groupKey: string): PolicySettingGroupMetaDto | null {
    return this.groupMeta()[groupKey] ?? null;
  }

  protected saveGroup(group: PolicyGroupConfig) {
    if (this.savingGroup() !== null) return;

    const validationErrors = this.validateGroup(group);
    this.fieldErrors.update(prev => {
      const next = { ...prev };
      for (const f of group.fields) {
        delete next[f.key];
      }
      return { ...next, ...validationErrors };
    });

    this.groupError.update(prev => {
      const next = { ...prev };
      delete next[group.groupKey];
      return next;
    });

    if (Object.keys(validationErrors).length > 0) {
      this.groupError.update(prev => ({
        ...prev,
        [group.groupKey]: 'Please fix the highlighted errors before saving.'
      }));
      return;
    }

    const payload: Record<string, string> = {};
    const form = this.formValues();
    for (const f of group.fields) {
      payload[f.key] = (form[f.key] ?? '').trim();
    }

    this.savingGroup.set(group.groupKey);
    this.service.updateSettings(payload).subscribe({
      next: res => {
        this.applyResponse(res);
        this.savingGroup.set(null);
        this.showGroupSuccess(group.groupKey, `${group.title} saved.`);
      },
      error: (err: unknown) => {
        const parsed = this.service.parseError(err, `We couldn't save ${group.title}. Please try again.`);
        this.savingGroup.set(null);
        this.groupError.update(prev => ({ ...prev, [group.groupKey]: parsed.message }));
        if (Object.keys(parsed.fieldErrors).length > 0) {
          this.fieldErrors.update(prev => ({ ...prev, ...parsed.fieldErrors }));
        }
      }
    });
  }

  private validateGroup(group: PolicyGroupConfig): Record<string, string> {
    const errors: Record<string, string> = {};
    const form = this.formValues();

    for (const f of group.fields) {
      const raw = (form[f.key] ?? '').trim();
      if ((f.type === 'text' || f.type === 'textarea') && f.maxLength && raw.length > f.maxLength) {
        errors[f.key] = `${f.label} must be at most ${f.maxLength} characters.`;
      } else if (f.type === 'number') {
        if (!/^-?\d+$/.test(raw)) {
          errors[f.key] = 'Enter a whole number.';
        } else {
          const n = Number(raw);
          if (f.min !== undefined && n < f.min) {
            errors[f.key] = `Must be at least ${f.min}.`;
          } else if (f.max !== undefined && n > f.max) {
            errors[f.key] = `Must be at most ${f.max}.`;
          }
        }
      }
    }

    if (group.groupKey === 'payment_methods') {
      const anyEnabled =
        this.getBool('payment.cash_enabled') ||
        this.getBool('payment.bank_transfer_enabled') ||
        this.getBool('payment.chapa_enabled');
      if (!anyEnabled) {
        errors['payment.cash_enabled'] = 'At least one payment method must stay enabled.';
      }
    }

    if (group.groupKey === 'freeze_policy') {
      const minRaw = (form['freeze.min_days'] ?? '').trim();
      const maxRaw = (form['freeze.max_days_per_membership'] ?? '').trim();
      if (/^\d+$/.test(minRaw) && /^\d+$/.test(maxRaw) && Number(minRaw) > Number(maxRaw)) {
        errors['freeze.min_days'] = 'Minimum freeze length cannot be greater than maximum freeze days.';
      }
    }

    return errors;
  }

  private applyResponse(res: PolicySettingsResponseDto) {
    const values: Record<string, string> = {};
    const active: Record<string, boolean> = {};
    for (const s of res.settings) {
      values[s.key] = s.value;
      active[s.key] = s.isActive;
    }
    const meta: Record<string, PolicySettingGroupMetaDto> = {};
    for (const g of res.groups) {
      meta[g.groupKey] = g;
    }
    this.savedValues.set({ ...values });
    this.formValues.set({ ...values });
    this.activeFlags.set(active);
    this.groupMeta.set(meta);
  }

  private clearFieldError(key: string) {
    if (this.fieldErrors()[key]) {
      this.fieldErrors.update(prev => {
        const next = { ...prev };
        delete next[key];
        return next;
      });
    }
  }

  private showGroupSuccess(groupKey: string, message: string) {
    const existing = this.successTimers.get(groupKey);
    if (existing) {
      clearTimeout(existing);
    }
    this.groupSuccess.update(prev => ({ ...prev, [groupKey]: message }));
    const timer = setTimeout(() => {
      this.groupSuccess.update(prev => {
        const next = { ...prev };
        delete next[groupKey];
        return next;
      });
      this.successTimers.delete(groupKey);
    }, 4000);
    this.successTimers.set(groupKey, timer);
  }
}
