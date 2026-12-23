import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { FaceDescriptorService } from '../receptionist/face-descriptor.service';
import { PaymentService, VerifyOnlinePaymentResponse } from './payment.service';

type ResultState = 'Checking' | 'Paid' | 'Pending' | 'Failed' | 'PaidNeedsReview' | 'Error';

@Component({
  selector: 'app-payment-result',
  imports: [RouterLink],
  template: `
    <section class="result-section">
      <div class="container">
        <div class="result-card">
          @switch (state()) {
            @case ('Checking') {
              <h1>CHECKING PAYMENT</h1>
              <p class="result-message">Please wait while we verify your payment with Chapa...</p>
            }
            @case ('Paid') {
              <h1>PAYMENT SUCCESSFUL</h1>
              <p class="result-message">{{ message() }}</p>
              @if (amountPaid() !== null) {
                <p class="result-amount">
                  Amount paid: <strong>{{ amountPaid() }} {{ currency() ?? 'ETB' }}</strong>
                </p>
              }
              @if (showFaceIdReminder()) {
                <p class="face-reminder" role="status">
                  Visit the reception desk to register your Face ID (optional). Please bring your ID.
                </p>
              }
              <div class="result-actions">
                <a class="pill-btn accent-btn" routerLink="/">Go to home</a>
              </div>
            }
            @case ('Pending') {
              <h1>PAYMENT PENDING</h1>
              <p class="result-message">{{ message() }}</p>
              <div class="result-actions">
                <button type="button" class="pill-btn accent-btn" (click)="recheck()">
                  Check again
                </button>
                <a class="pill-btn outline-btn" routerLink="/pricing">Back to pricing</a>
              </div>
            }
            @case ('Failed') {
              <h1>PAYMENT NOT COMPLETED</h1>
              <p class="result-message">{{ message() }}</p>
              <div class="result-actions">
                <a class="pill-btn accent-btn" routerLink="/pricing">Back to pricing</a>
              </div>
            }
            @case ('PaidNeedsReview') {
              <h1>PAYMENT RECEIVED</h1>
              <p class="result-message">{{ message() }}</p>
              <div class="result-actions">
                <a class="pill-btn outline-btn" routerLink="/">Go to home</a>
              </div>
            }
            @default {
              <h1>PAYMENT STATUS UNKNOWN</h1>
              <p class="result-message">{{ message() }}</p>
              <div class="result-actions">
                <a class="pill-btn accent-btn" routerLink="/pricing">Back to pricing</a>
              </div>
            }
          }
        </div>
      </div>
    </section>
  `,
  styles: [`
    .result-section {
      padding: 64px 0 80px;
    }

    .container {
      width: 100%;
      padding-inline: 5%;
      display: flex;
      justify-content: center;
    }

    .result-card {
      width: 100%;
      max-width: 520px;
      padding: 28px 24px;
      border-radius: 24px;
      border: 1px solid var(--border);
      background: var(--surface);
      box-shadow: 0 0 28px color-mix(in srgb, var(--accent, #ff5a1f) 14%, transparent);
    }

    h1 {
      font-family: 'Barlow Condensed', 'Segoe UI', system-ui, sans-serif;
      font-weight: 800;
      font-size: clamp(1.75rem, 4vw, 2.3rem);
      margin: 0 0 12px;
      line-height: 1.08;
    }

    .result-message {
      margin: 0 0 16px;
      line-height: 1.5;
      opacity: 0.9;
    }

    .result-amount {
      margin: 0 0 20px;
      font-size: 0.98rem;
    }

    .result-actions {
      display: flex;
      flex-wrap: wrap;
      gap: 12px;
    }

    .face-reminder {
      margin: 0 0 20px;
      padding: 12px 14px;
      border-radius: 12px;
      border: 1px solid var(--border);
      background: var(--surface-alt, var(--surface));
      font-size: 0.94rem;
      line-height: 1.45;
    }
  `]
})
export class PaymentResult implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly paymentService = inject(PaymentService);
  private readonly auth = inject(AuthService);
  private readonly faceDescriptorService = inject(FaceDescriptorService);

  private verifyStarted = false;
  private txRef: string | null = null;

  protected readonly state = signal<ResultState>('Checking');
  protected readonly message = signal('');
  protected readonly amountPaid = signal<number | null>(null);
  protected readonly currency = signal<string | null>(null);
  protected readonly showFaceIdReminder = signal(false);

  ngOnInit() {
    if (this.verifyStarted) return;
    this.verifyStarted = true;

    this.txRef = this.route.snapshot.queryParamMap.get('tx_ref');
    if (!this.txRef) {
      this.state.set('Error');
      this.message.set('Missing payment reference. Please return to pricing and try again.');
      return;
    }

    this.verify(this.txRef);
  }

  protected recheck() {
    if (!this.txRef) return;
    this.state.set('Checking');
    this.verify(this.txRef);
  }

  private verify(txRef: string) {
    this.paymentService.verifyChapa(txRef).subscribe({
      next: (res: VerifyOnlinePaymentResponse) => {
        this.message.set(res.message);
        this.amountPaid.set(res.amountPaid ?? null);
        this.currency.set(res.currency ?? null);

        switch (res.status) {
          case 'Paid':
            this.state.set('Paid');
            this.loadFaceStatus();
            break;
          case 'Pending':
            this.state.set('Pending');
            break;
          case 'Failed':
            this.state.set('Failed');
            break;
          case 'PaidNeedsReview':
            this.state.set('PaidNeedsReview');
            break;
          default:
            this.state.set('Error');
            break;
        }
      },
      error: err => {
        this.state.set('Error');
        this.message.set(err?.error?.detail ?? 'Could not verify payment right now. Please try again.');
      }
    });
  }

  private loadFaceStatus() {
    if (!this.auth.isCustomer()) return;
    this.faceDescriptorService.getMyFaceStatus().subscribe({
      next: status => {
        this.showFaceIdReminder.set(status.hasActiveMembership && !status.hasFaceRegistered);
      },
      error: () => {
        this.showFaceIdReminder.set(false);
      }
    });
  }
}
