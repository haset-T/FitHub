import { DOCUMENT, Injectable, inject, signal } from '@angular/core';

export type Theme = 'dark' | 'light';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly current = signal<Theme>(this.readSaved());

  readonly theme = this.current.asReadonly();

  constructor() {
    this.apply(this.current());
  }

  toggle() {
    const next: Theme = this.current() === 'dark' ? 'light' : 'dark';
    this.current.set(next);
    this.apply(next);

    try {
      localStorage.setItem('fithub-theme', next);
    } catch {
      // The theme still works if the browser blocks storage.
    }
  }

  private apply(theme: Theme) {
    this.document.documentElement.setAttribute('data-theme', theme);
  }

  private readSaved(): Theme {
    try {
      return localStorage.getItem('fithub-theme') === 'light' ? 'light' : 'dark';
    } catch {
      return 'dark';
    }
  }
}
