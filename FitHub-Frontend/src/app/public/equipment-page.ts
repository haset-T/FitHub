import { Location } from '@angular/common';
import { Component, inject } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-equipment-page',
  imports: [RouterLink],
  template: `
    <section class="equipment-placeholder">
      <div class="card">
        <h1>Explore Equipment</h1>
        <p>Coming soon.</p>
        <div class="actions">
          <button type="button" class="btn primary" (click)="goBack()">&larr; Go back</button>
          <a routerLink="/" class="btn ghost">Home</a>
        </div>
      </div>
    </section>
  `,
  styles: `
    .equipment-placeholder {
      min-height: 60vh;
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 32px 16px;
    }

    .card {
      max-width: 460px;
      width: 100%;
      padding: 36px 28px;
      border-radius: 20px;
      border: 1px solid var(--border);
      background: var(--surface);
      text-align: center;
    }

    h1 {
      margin: 0 0 10px;
      font-size: 1.8rem;
      font-weight: 800;
    }

    p {
      margin: 0 0 24px;
      opacity: 0.85;
      font-size: 1.05rem;
    }

    .actions {
      display: flex;
      flex-wrap: wrap;
      gap: 10px;
      justify-content: center;
    }

    .btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      padding: 10px 18px;
      border-radius: 10px;
      font-weight: 700;
      text-decoration: none;
      cursor: pointer;
    }

    .btn.primary {
      background: var(--accent);
      border: 1px solid var(--accent);
      color: var(--background);
    }

    .btn.ghost {
      background: transparent;
      border: 1px solid var(--border);
      color: var(--text);
    }
  `
})
export class EquipmentPage {
  private readonly location = inject(Location);

  protected goBack() {
    this.location.back();
  }
}
