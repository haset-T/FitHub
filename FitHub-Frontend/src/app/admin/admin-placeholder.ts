import { Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { map } from 'rxjs';

@Component({
  selector: 'app-admin-placeholder',
  standalone: true,
  template: `
    <section class="placeholder-page">
      <div class="placeholder-card">
        <h1>{{ title() }}</h1>
        <p class="coming-soon">Coming soon</p>
      </div>
    </section>
  `,
  styles: [
    `
      .placeholder-page {
        padding: 1.5rem;
        max-width: 900px;
      }

      .placeholder-card {
        background: var(--surface, #ffffff);
        border: 1px solid var(--border, #e5e7eb);
        border-radius: 10px;
        padding: 2rem;
      }

      h1 {
        margin: 0 0 0.5rem;
        font-size: 1.5rem;
      }

      .coming-soon {
        margin: 0;
        opacity: 0.75;
        font-size: 0.95rem;
      }
    `
  ]
})
export class AdminPlaceholder {
  private route = inject(ActivatedRoute);
  protected readonly title = toSignal(
    this.route.data.pipe(map(data => (data['title'] as string) ?? 'Admin')),
    { initialValue: 'Admin' }
  );
}
