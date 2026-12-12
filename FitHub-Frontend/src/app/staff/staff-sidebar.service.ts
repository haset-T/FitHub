import { Injectable, signal } from '@angular/core';

const SIDEBAR_STORAGE_KEY = 'fithub.sidebarCollapsed';

function readCollapsedState(): boolean {
  try {
    return localStorage.getItem(SIDEBAR_STORAGE_KEY) === 'true';
  } catch {
    return false;
  }
}

@Injectable({ providedIn: 'root' })
export class StaffSidebarService {
  readonly collapsed = signal(readCollapsedState());
  readonly mobileOpen = signal(false);

  toggle() {
    if (typeof window !== 'undefined' && window.innerWidth <= 720) {
      this.mobileOpen.update(open => !open);
      return;
    }

    const next = !this.collapsed();
    this.collapsed.set(next);
    try {
      localStorage.setItem(SIDEBAR_STORAGE_KEY, String(next));
    } catch {
      // Ignore storage errors
    }
  }

  closeMobile() {
    this.mobileOpen.set(false);
  }
}
