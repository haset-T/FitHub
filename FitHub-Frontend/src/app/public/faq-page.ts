import { Component, signal } from '@angular/core';

interface FaqItem {
  question: string;
  answer: string;
}

@Component({
  selector: 'app-faq-page',
  template: `
    <section class="faq-section">
      <div class="container faq-grid">
        <div class="faq-left">
          <h1>QUESTIONS PEOPLE ASK</h1>
        </div>
        <div class="faq-list">
          @for (item of faqs; track item.question; let i = $index) {
            <div class="faq-item" [class.faq-open]="openFaqIndex() === i">
              <button
                type="button"
                class="faq-trigger"
                (click)="toggleFaq(i)"
                [attr.aria-expanded]="openFaqIndex() === i"
              >
                <span>{{ item.question }}</span>
                <span class="faq-icon" aria-hidden="true">{{ openFaqIndex() === i ? '−' : '+' }}</span>
              </button>
              @if (openFaqIndex() === i) {
                <div class="faq-answer">{{ item.answer }}</div>
              }
            </div>
          }
        </div>
      </div>
    </section>
  `,
  styles: [`
    .container {
      width: 100%;
      padding-inline: 5%;
    }

    .faq-section {
      padding: 72px 0;
    }

    .faq-grid {
      display: grid;
      grid-template-columns: 0.8fr 1.2fr;
      gap: 36px;
      align-items: start;
    }

    .faq-left h1 {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      letter-spacing: 0.02em;
      font-size: clamp(2.2rem, 4.5vw, 3.2rem);
      line-height: 1.05;
      margin: 0;
    }

    .faq-list {
      display: grid;
      gap: 12px;
    }

    .faq-item {
      border: 1px solid var(--border);
      border-radius: 20px;
      background: var(--surface);
      overflow: hidden;
    }

    .faq-open {
      border-color: var(--accent);
    }

    .faq-trigger {
      width: 100%;
      display: flex;
      align-items: center;
      justify-content: space-between;
      gap: 16px;
      padding: 18px 22px;
      background: transparent;
      border: none;
      border-radius: 0;
      color: var(--text);
      font-weight: 600;
      font-size: 1rem;
      text-align: left;
    }

    .faq-trigger:hover {
      box-shadow: none;
    }

    .faq-icon {
      font-size: 1.25rem;
      color: var(--accent);
      flex-shrink: 0;
    }

    .faq-answer {
      padding: 0 22px 18px;
      opacity: 0.88;
      line-height: 1.55;
    }

    @media (max-width: 900px) {
      .faq-grid {
        grid-template-columns: 1fr;
      }
    }
  `]
})
export class FaqPage {
  protected readonly openFaqIndex = signal<number | null>(0);

  protected readonly faqs: FaqItem[] = [
    {
      question: 'Can I join without an online account?',
      answer: 'Yes. Register in person at the front desk.'
    },
    {
      question: 'Can I start on a later date?',
      answer: 'Yes. You choose your membership start day.'
    },
    {
      question: 'How can I pay?',
      answer: 'At the desk, by cash or bank transfer.'
    }
  ];

  protected toggleFaq(index: number) {
    this.openFaqIndex.set(this.openFaqIndex() === index ? null : index);
  }
}
