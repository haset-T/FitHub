import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

import { GYM_INFO } from '../landing/gym-info.config';

@Component({
  selector: 'app-contact-page',
  imports: [RouterLink],
  template: `
    <section class="contact-section">
      <div class="container">
        <div class="contact-banner">
          <div class="contact-copy">
            <h1>READY TO BEGIN?</h1>
            @if (gymInfo.phone.trim()) {
              <p class="contact-phone">{{ gymInfo.phone }}</p>
            }
          </div>
          <a class="pill-btn dark-btn" routerLink="/register">Join now</a>
        </div>

        @if (gymInfo.address.trim() || gymInfo.openingHours.trim()) {
          <div class="contact-details">
            @if (gymInfo.address.trim()) {
              <div class="detail-card">
                <h2>Address</h2>
                <p>{{ gymInfo.address }}</p>
              </div>
            }
            @if (gymInfo.openingHours.trim()) {
              <div class="detail-card">
                <h2>Opening hours</h2>
                <p>{{ gymInfo.openingHours }}</p>
              </div>
            }
          </div>
        }
      </div>
    </section>
  `,
  styles: [`
    .container {
      width: 100%;
      padding-inline: 5%;
    }

    .contact-section {
      padding: 56px 0 72px;
    }

    .contact-banner {
      background: var(--accent);
      color: var(--background);
      border-radius: 36px;
      padding: 40px 32px;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 20px;
      flex-wrap: wrap;
    }

    .contact-copy h1 {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      letter-spacing: 0.02em;
      font-size: clamp(2.2rem, 4.5vw, 3.2rem);
      margin: 0;
      line-height: 1;
    }

    .contact-phone {
      margin: 8px 0 0;
      font-weight: 600;
      font-size: 1.05rem;
    }

    .pill-btn {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      padding: 11px 24px;
      border-radius: 999px;
      font-weight: 600;
      font-size: 0.95rem;
      text-decoration: none;
      border: 1px solid transparent;
      cursor: pointer;
    }

    .dark-btn {
      background: var(--background);
      color: var(--text);
      border-color: var(--background);
    }

    .contact-details {
      margin-top: 24px;
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
      gap: 20px;
    }

    .detail-card {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: 24px;
      padding: 24px;
    }

    .detail-card h2 {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      margin: 0 0 8px;
      font-size: 1.35rem;
      color: var(--accent);
    }

    .detail-card p {
      margin: 0;
      opacity: 0.88;
    }
  `]
})
export class ContactPage {
  protected readonly gymInfo = GYM_INFO;
}
