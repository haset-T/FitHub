import { DecimalPipe } from '@angular/common';
import { Component, HostListener, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { AdminDailyPriceService } from './admin-daily-price.service';

@Component({
  selector: 'app-admin-daily-price',
  standalone: true,
  imports: [FormsModule, DecimalPipe],
  templateUrl: './admin-daily-price.html',
  styleUrl: './admin-daily-price.css'
})
export class AdminDailyPrice implements OnInit, OnDestroy {
  private service = inject(AdminDailyPriceService);
  private successTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly currentPrice = signal<number | null>(null);
  protected readonly loading = signal(true);
  protected readonly loadError = signal<string | null>(null);

  protected readonly priceInput = signal<number | string>('');
  protected readonly touched = signal(false);
  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly successMessage = signal<string | null>(null);
  protected readonly confirmOpen = signal(false);

  protected readonly priceError = computed<string | null>(() => {
    const raw = this.priceInput();
    if (raw === '' || raw === null || raw === undefined) {
      return 'Enter a price from 0.01 to 1,000,000 with at most 2 decimal places.';
    }
    const num = Number(raw);
    if (!Number.isFinite(num) || num < 0.01 || num > 1000000) {
      return 'Enter a price from 0.01 to 1,000,000 with at most 2 decimal places.';
    }
    if (Math.round(num * 100) !== num * 100) {
      return 'The price can have at most 2 decimal places.';
    }
    return null;
  });

  protected readonly isUnchanged = computed(() => {
    const current = this.currentPrice();
    if (current === null) return false;
    const raw = this.priceInput();
    if (raw === '' || raw === null || raw === undefined) return false;
    return Number(raw) === current;
  });

  protected readonly canSubmit = computed(
    () => !this.saving() && !this.priceError() && !this.isUnchanged()
  );

  ngOnInit() {
    this.loadPrice();
  }

  ngOnDestroy() {
    if (this.successTimer !== null) {
      clearTimeout(this.successTimer);
    }
  }

  @HostListener('document:keydown.escape')
  onEscapeKey() {
    if (this.confirmOpen() && !this.saving()) {
      this.closeConfirm();
    }
  }

  protected loadPrice() {
    this.loading.set(true);
    this.loadError.set(null);
    this.currentPrice.set(null);

    this.service.getPrice().subscribe({
      next: price => {
        this.currentPrice.set(price);
        this.priceInput.set(price ?? '');
        this.touched.set(false);
        this.saveError.set(null);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.loadError.set(
          this.service.extractErrorMessage(err, "We couldn't load the daily price. Please try again.")
        );
        this.loading.set(false);
      }
    });
  }

  protected openConfirm() {
    this.touched.set(true);
    if (!this.canSubmit()) {
      return;
    }
    this.saveError.set(null);
    this.confirmOpen.set(true);
  }

  protected closeConfirm() {
    if (this.saving()) return;
    this.confirmOpen.set(false);
  }

  protected confirmSave() {
    if (!this.canSubmit()) return;

    const newPrice = Number(this.priceInput());
    this.saving.set(true);
    this.saveError.set(null);

    this.service.setPrice(newPrice).subscribe({
      next: () => {
        this.saving.set(false);
        this.confirmOpen.set(false);
        this.showSuccess('Daily price updated.');
        this.loadPrice();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.confirmOpen.set(false);
        this.saveError.set(
          this.service.extractErrorMessage(err, "We couldn't save the daily price. Please try again.")
        );
      }
    });
  }

  private showSuccess(message: string) {
    if (this.successTimer !== null) {
      clearTimeout(this.successTimer);
    }
    this.successMessage.set(message);
    this.successTimer = setTimeout(() => {
      this.successMessage.set(null);
      this.successTimer = null;
    }, 4000);
  }
}
