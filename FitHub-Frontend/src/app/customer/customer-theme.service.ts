import { Injectable, signal } from '@angular/core';

export type CustomerColorTheme = 'cyan' | 'sunset' | 'neon' | 'forest';

const STORAGE_KEY = 'fithub-customer-theme';
const VALID_THEMES: readonly CustomerColorTheme[] = ['cyan', 'sunset', 'neon', 'forest'];

@Injectable({ providedIn: 'root' })
export class CustomerThemeService {
  private readonly current = signal<CustomerColorTheme>(this.readSaved());

  readonly colorTheme = this.current.asReadonly();
  readonly availableThemes: readonly CustomerColorTheme[] = VALID_THEMES;

  setTheme(theme: CustomerColorTheme) {
    this.current.set(theme);

    try {
      localStorage.setItem(STORAGE_KEY, theme);
    } catch {
      // Ignore storage errors so the theme still works for this session.
    }
  }

  private readSaved(): CustomerColorTheme {
    try {
      const saved = localStorage.getItem(STORAGE_KEY) as CustomerColorTheme | null;
      return saved && VALID_THEMES.includes(saved) ? saved : 'cyan';
    } catch {
      return 'cyan';
    }
  }
}
