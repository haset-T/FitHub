import { DatePipe } from '@angular/common';
import { Component, input, output } from '@angular/core';

import { MyStreaks } from './customer-data.service';

@Component({
  selector: 'app-streak-badge',
  imports: [DatePipe],
  template: `
    <button
      type="button"
      class="streak-pill"
      [class.at-risk]="(streaks()?.dailyAtRisk ?? false) || (streaks()?.weeklyAtRisk ?? false)"
      (click)="openRequested.emit()"
      aria-label="View daily and weekly streaks"
    >
      <span class="flame" aria-hidden="true">&#128293;</span>
      <span class="vals">
        <strong>{{ streaks()?.dailyCurrent ?? 0 }}d</strong>
        <span class="sep">&middot;</span>
        <strong>{{ streaks()?.weeklyCurrent ?? 0 }}w</strong>
      </span>
    </button>
  `,
  styles: `
    .streak-pill {
      display: inline-flex;
      align-items: center;
      gap: 8px;
      padding: 9px 14px;
      border-radius: 999px;
      border: 1px solid var(--c-border);
      background: var(--c-card);
      color: var(--c-text);
      font-weight: 800;
      font-size: 0.92rem;
      cursor: pointer;
      box-shadow: 0 0 18px -8px var(--c-glow);
      flex-shrink: 0;
    }

    .streak-pill:hover {
      background: var(--c-card-hover);
      border-color: var(--c-accent);
    }

    .streak-pill.at-risk {
      border-color: #f59e0b;
      box-shadow: 0 0 20px -8px rgba(245, 158, 11, 0.55);
    }

    .vals {
      display: inline-flex;
      align-items: center;
      gap: 5px;
    }

    .sep {
      opacity: 0.5;
    }

    .flame {
      display: inline-block;
      animation: flamePulse 1.6s ease-in-out infinite;
    }

    @keyframes flamePulse {
      0%, 100% { transform: scale(1) rotate(-3deg); }
      50% { transform: scale(1.12) rotate(3deg); }
    }

    @media (prefers-reduced-motion: reduce) {
      .flame { animation: none; }
    }
  `
})
export class StreakBadgeComponent {
  readonly streaks = input<MyStreaks | null>(null);
  readonly openRequested = output<void>();
}
