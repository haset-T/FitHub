import { Component } from '@angular/core';

@Component({
  selector: 'app-about-page',
  template: `
    <section class="about-section">
      <div class="container about-grid">
        <div class="about-media">
          <div class="about-shape" role="img" aria-label="Inside FitHub"></div>
        </div>
        <div class="about-copy">
          <h1>A GYM THAT TELLS YOU EVERYTHING UP FRONT</h1>
          <p>
            No need to feel shy about asking the price. Every package is here, with its length and cost, before you visit.
          </p>
        </div>
      </div>
    </section>
  `,
  styles: [`
    .container {
      width: 100%;
      padding-inline: 5%;
    }

    .about-section {
      padding: 72px 0;
    }

    .about-grid {
      display: grid;
      grid-template-columns: 0.95fr 1.05fr;
      gap: 44px;
      align-items: center;
    }

    .about-shape {
      width: 100%;
      height: 340px;
      border-radius: 32px 180px 32px 32px;
      border: 1px solid var(--border);
      background:
        radial-gradient(circle at 75% 30%, color-mix(in srgb, var(--accent) 35%, transparent), transparent 55%),
        linear-gradient(135deg, var(--surface), color-mix(in srgb, var(--accent) 16%, var(--background)));
    }

    .about-copy h1 {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      letter-spacing: 0.02em;
      font-size: clamp(2.2rem, 4.5vw, 3.4rem);
      line-height: 1.05;
      margin: 0 0 16px;
    }

    .about-copy p {
      font-size: 1.05rem;
      line-height: 1.65;
      margin: 0;
      opacity: 0.88;
    }

    @media (max-width: 900px) {
      .about-grid {
        grid-template-columns: 1fr;
      }
    }
  `]
})
export class AboutPage {}
