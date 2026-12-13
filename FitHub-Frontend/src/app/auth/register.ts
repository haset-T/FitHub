import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-register',
  imports: [RouterLink],
  template: `
    <main class="register-page">
      <section class="panel register-card">
        <h1>Join FitHub</h1>
        <p>Online registration is coming soon. You can also register in person at the front desk.</p>
        <div class="register-actions">
          <a class="primary-btn" routerLink="/">Back to home</a>
          <a class="secondary-link" routerLink="/login">Log in</a>
        </div>
      </section>
    </main>
  `,
  styles: [`
    .register-page {
      min-height: calc(100vh - 80px);
      display: flex;
      align-items: center;
      justify-content: center;
      padding: 24px;
    }

    .register-card {
      max-width: 440px;
      width: 100%;
      text-align: center;
      display: grid;
      gap: 14px;
    }

    .register-card h1 {
      margin: 0;
    }

    .register-card p {
      margin: 0;
      opacity: 0.85;
    }

    .register-actions {
      display: flex;
      justify-content: center;
      align-items: center;
      gap: 16px;
      margin-top: 8px;
      flex-wrap: wrap;
    }

    .secondary-link {
      color: var(--accent);
      text-decoration: none;
      font-weight: 600;
    }
  `]
})
export class Register {}
