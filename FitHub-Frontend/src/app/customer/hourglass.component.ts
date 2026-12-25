import { Component, computed, input } from '@angular/core';

let nextHgId = 0;

@Component({
  selector: 'app-hourglass',
  template: `
    <div
      class="hg-shell"
      [class.is-small]="size() === 'sm'"
      [class.is-frozen]="frozen()"
      [class.is-flipping]="flipping()"
    >
      <svg class="hg-svg" viewBox="0 0 120 156" role="img" [attr.aria-label]="ariaLabel()">
        <defs>
          <!-- Smooth curved hourglass interior clip paths -->
          <clipPath [attr.id]="topClipId">
            <path d="M26 22 C26 52, 54 60, 56 76 H64 C66 60, 94 52, 94 22 Z" />
          </clipPath>
          <clipPath [attr.id]="botClipId">
            <path d="M56 80 H64 C66 96, 94 104, 94 134 H26 C26 104, 54 96, 56 80 Z" />
          </clipPath>
          <linearGradient [attr.id]="capGradId" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stop-color="#8b5e3c" />
            <stop offset="50%" stop-color="#6b4423" />
            <stop offset="100%" stop-color="#4a2e16" />
          </linearGradient>
        </defs>

        <!-- Rounded wooden-style caps -->
        <rect [attr.fill]="'url(#' + capGradId + ')'" x="14" y="8" width="92" height="12" rx="6" />
        <rect [attr.fill]="'url(#' + capGradId + ')'" x="14" y="136" width="92" height="12" rx="6" />
        <!-- Subtle wooden side pillars -->
        <rect class="hg-pillar" x="20" y="19" width="4" height="118" rx="2" />
        <rect class="hg-pillar" x="96" y="19" width="4" height="118" rx="2" />

        <!-- Smooth glass body -->
        <path
          class="hg-glass"
          d="M26 20 C26 52, 54 60, 56 76 V80 C54 96, 26 104, 26 136 H94 C94 104, 66 96, 64 80 V76 C66 60, 94 52, 94 20 Z"
        />

        <!-- Upper sand with curved meniscus -->
        @if (topFraction() > 0) {
          <path
            class="hg-sand"
            [attr.d]="topSandPath()"
            [attr.clip-path]="'url(#' + topClipId + ')'"
          />
        }

        <!-- Lower sand mound -->
        @if (bottomFraction() > 0) {
          <path
            class="hg-sand"
            [attr.d]="bottomSandPath()"
            [attr.clip-path]="'url(#' + botClipId + ')'"
          />
        }

        <!-- Soft glass shine highlight -->
        <path
          class="hg-shine"
          d="M34 28 C34 48, 48 56, 52 68"
        />
        <path
          class="hg-shine"
          d="M34 128 C34 110, 48 100, 52 88"
        />
      </svg>
    </div>
  `,
  styles: `
    .hg-shell {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 120px;
      height: 152px;
      flex-shrink: 0;
    }

    .hg-shell.is-small {
      width: 50px;
      height: 64px;
    }

    .hg-svg {
      width: 100%;
      height: 100%;
      filter: drop-shadow(0 0 10px var(--c-glow));
    }

    .hg-shell.is-small .hg-svg {
      filter: drop-shadow(0 0 5px var(--c-glow));
    }

    .hg-shell.is-flipping .hg-svg {
      animation: hgFlipOnce 0.85s cubic-bezier(0.22, 1, 0.36, 1) 1;
    }

    @keyframes hgFlipOnce {
      from { transform: rotate(0deg); }
      to { transform: rotate(180deg); }
    }

    .hg-pillar {
      fill: #5c3a1e;
      opacity: 0.72;
    }

    .hg-glass {
      fill: color-mix(in srgb, var(--c-card-hover) 50%, transparent);
      stroke: color-mix(in srgb, var(--c-text) 28%, transparent);
      stroke-width: 2;
    }

    .hg-sand {
      fill: var(--c-accent);
      transition: d 0.5s ease;
    }

    .hg-shell.is-frozen .hg-sand {
      fill: #38bdf8;
      opacity: 0.72;
    }

    .hg-shell.is-frozen .hg-svg {
      filter: drop-shadow(0 0 12px rgba(56, 189, 248, 0.45));
    }

    .hg-shine {
      fill: none;
      stroke: rgba(255, 255, 255, 0.42);
      stroke-width: 3;
      stroke-linecap: round;
    }

    @media (prefers-reduced-motion: reduce) {
      .hg-shell.is-flipping .hg-svg {
        animation: none;
      }
      .hg-sand {
        transition: none;
      }
    }
  `
})
export class HourglassComponent {
  readonly progress = input<number>(0); // 1 = full top (start), 0 = empty top (expired/done)
  readonly frozen = input<boolean>(false);
  readonly flipping = input<boolean>(false);
  readonly size = input<'lg' | 'sm'>('lg');
  readonly ariaLabel = input<string>('Membership hourglass');

  private readonly uid = ++nextHgId;
  protected readonly topClipId = `hg-top-${this.uid}`;
  protected readonly botClipId = `hg-bot-${this.uid}`;
  protected readonly capGradId = `hg-cap-${this.uid}`;

  protected readonly topFraction = computed(() => Math.min(1, Math.max(0, this.progress())));
  protected readonly bottomFraction = computed(() => {
    const p = this.topFraction();
    return p === 0 ? 0 : Math.min(1, Math.max(0, 1 - p));
  });

  protected readonly topSandPath = computed(() => {
    const h = 50 * this.topFraction();
    const y = 76 - h;
    const curve = Math.max(2, h * 0.14);
    return `M22 ${y} Q60 ${y + curve} 98 ${y} V78 H22 Z`;
  });

  protected readonly bottomSandPath = computed(() => {
    const h = 50 * this.bottomFraction();
    const y = 134 - h;
    const peak = Math.max(2, Math.min(10, h * 0.25));
    return `M22 ${y} Q60 ${y - peak} 98 ${y} V138 H22 Z`;
  });
}
