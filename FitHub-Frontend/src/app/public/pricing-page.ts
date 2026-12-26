import { DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, HostListener, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { TranslatePipe, TranslateService } from '@ngx-translate/core';

import { AuthService } from '../auth/auth.service';
import { CustomerDataService, MembershipRequestItem } from '../customer/customer-data.service';
import { DailyPriceService } from '../landing/daily-price.service';
import { MembershipPackage } from '../membership-packages/membership-package';
import { MembershipPackageService } from '../membership-packages/membership-package.service';
import { PaymentService } from '../payments/payment.service';

export interface ActivePackageDiscount {
  membershipPackageId: number;
  offerName: string;
  percentage: number;
  endDate: string;
}

export interface DayChipOption {
  iso: string;
  weekday: string;
  dayNum: string;
}

@Component({
  selector: 'app-pricing-page',
  imports: [RouterLink, DecimalPipe, TranslatePipe],
  templateUrl: './pricing-page.html',
  styleUrl: './pricing-page.css'
})
export class PricingPage implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly packageService = inject(MembershipPackageService);
  private readonly dailyPriceService = inject(DailyPriceService);
  private readonly auth = inject(AuthService);
  private readonly customerData = inject(CustomerDataService);
  private readonly paymentService = inject(PaymentService);
  private readonly translate = inject(TranslateService);

  protected readonly packages = signal<MembershipPackage[]>([]);
  protected readonly activeDiscounts = signal<ActivePackageDiscount[]>([]);
  protected readonly packagesLoading = signal(true);
  protected readonly packagesError = signal(false);
  protected readonly dailyPrice = signal<number | null>(null);

  protected readonly activeTab = signal<'memberships' | 'dailyPass'>('memberships');
  protected readonly selectedPackage = signal<MembershipPackage | null>(null);
  protected readonly pendingRequest = signal<MembershipRequestItem | null>(null);
  protected readonly deskSuccess = signal<MembershipRequestItem | null>(null);
  protected readonly submittingDesk = signal(false);

  protected readonly isLoggedIn = computed(() => this.auth.user() !== null);
  protected readonly isCustomer = this.auth.isCustomer;

  protected readonly todayEthiopia = this.formatEthiopiaDate(0);
  protected readonly nextSevenDays: DayChipOption[] = this.buildNextSevenDays();

  private readonly startDates = signal<Record<number, string>>({});
  protected readonly selectedDailyDates = signal<string[]>([]);
  protected readonly dailyTotal = computed(() => {
    const price = this.dailyPrice();
    return price === null ? 0 : price * this.selectedDailyDates().length;
  });

  protected readonly buyingPackageId = signal<number | null>(null);
  protected readonly buyingDailyPass = signal(false);
  protected readonly paymentError = signal<string | null>(null);

  /** Only the single lowest real price/month package gets "Best value" (when 2+ packages exist). */
  protected readonly bestValuePackageId = computed<number | null>(() => {
    const list = this.packages();
    if (list.length < 2) return null;
    let best = list[0];
    let bestMonthly = this.pricePerMonth(best);
    for (let i = 1; i < list.length; i++) {
      const m = this.pricePerMonth(list[i]);
      if (m < bestMonthly) {
        bestMonthly = m;
        best = list[i];
      }
    }
    return best.id;
  });

  ngOnInit() {
    if (this.auth.user() === null) {
      this.auth.loadCurrentUser().subscribe();
    }
    this.loadPackages();
    this.http.get<ActivePackageDiscount[]>('/api/discount-offers/active').subscribe({
      next: list => this.activeDiscounts.set(list ?? []),
      error: () => this.activeDiscounts.set([])
    });
    this.dailyPriceService.getDailyPrice().subscribe(res => {
      this.dailyPrice.set(res ? res.price : null);
    });
    if (this.auth.isCustomer()) {
      this.loadPendingRequest();
    }
  }

  private loadPendingRequest() {
    this.customerData.getMyMembershipRequests().subscribe({
      next: list => {
        const pending = (list ?? []).find(r => r.status === 'Pending') ?? null;
        this.pendingRequest.set(pending);
      },
      error: () => {}
    });
  }

  protected getStartDate(packageId: number): string {
    return this.startDates()[packageId] ?? this.todayEthiopia;
  }

  protected setStartDate(packageId: number, value: string) {
    this.startDates.update(curr => ({ ...curr, [packageId]: value || this.todayEthiopia }));
  }

  protected discountFor(packageId: number): ActivePackageDiscount | null {
    return this.activeDiscounts().find(d => d.membershipPackageId === packageId) ?? null;
  }

  protected discountedPrice(pkg: MembershipPackage): number {
    const discount = this.discountFor(pkg.id);
    if (!discount) return pkg.price;
    return Math.round(pkg.price * (100 - discount.percentage)) / 100;
  }

  protected pricePerMonth(pkg: MembershipPackage): number {
    const effective = this.discountedPrice(pkg);
    return pkg.durationInMonths > 0 ? effective / pkg.durationInMonths : effective;
  }

  protected isBestValue(pkg: MembershipPackage): boolean {
    return this.bestValuePackageId() === pkg.id;
  }

  protected openCheckout(pkg: MembershipPackage) {
    this.paymentError.set(null);
    this.deskSuccess.set(null);
    this.selectedPackage.set(pkg);
  }

  protected closeCheckout() {
    if (this.buyingPackageId() !== null || this.submittingDesk()) return;
    this.selectedPackage.set(null);
    this.paymentError.set(null);
    this.deskSuccess.set(null);
  }

  protected requestPayAtReception(packageId: number) {
    if (this.submittingDesk() || this.buyingPackageId() !== null || this.pendingRequest()) {
      return;
    }

    this.paymentError.set(null);
    this.submittingDesk.set(true);

    this.customerData.createMyMembershipRequest(packageId, this.getStartDate(packageId)).subscribe({
      next: created => {
        this.submittingDesk.set(false);
        this.deskSuccess.set(created);
        this.pendingRequest.set(created);
      },
      error: (err: HttpErrorResponse) => {
        this.submittingDesk.set(false);
        this.paymentError.set(
          err?.error?.detail ?? this.translate.instant('public.packages.deskRequestError')
        );
      }
    });
  }

  @HostListener('document:keydown.escape')
  protected onEscape() {
    if (this.selectedPackage()) {
      this.closeCheckout();
    }
  }

  protected toggleDailyDate(iso: string) {
    this.paymentError.set(null);
    const current = this.selectedDailyDates();
    if (current.includes(iso)) {
      this.selectedDailyDates.set(current.filter(d => d !== iso));
      return;
    }
    if (current.length >= 7) {
      this.paymentError.set(this.translate.instant('public.packages.maxDatesError'));
      return;
    }
    this.selectedDailyDates.set([...current, iso].sort());
  }

  protected isDailySelected(iso: string): boolean {
    return this.selectedDailyDates().includes(iso);
  }

  protected buyMembership(packageId: number) {
    this.paymentError.set(null);
    this.buyingPackageId.set(packageId);

    this.paymentService
      .initializeChapa({
        membershipPackageId: packageId,
        startDate: this.getStartDate(packageId)
      })
      .subscribe({
        next: res => {
          window.location.href = res.checkoutUrl;
        },
        error: err => {
          this.buyingPackageId.set(null);
          this.paymentError.set(
            err?.error?.detail ?? this.translate.instant('public.packages.paymentStartError')
          );
        }
      });
  }

  protected buyDailyPass() {
    const dates = this.selectedDailyDates();
    if (dates.length === 0) return;

    this.paymentError.set(null);
    this.buyingDailyPass.set(true);

    this.paymentService
      .initializeChapa({ dailyPassDates: dates })
      .subscribe({
        next: res => {
          window.location.href = res.checkoutUrl;
        },
        error: err => {
          this.buyingDailyPass.set(false);
          this.paymentError.set(
            err?.error?.detail ?? this.translate.instant('public.packages.paymentStartError')
          );
        }
      });
  }

  protected loadPackages() {
    this.packagesLoading.set(true);
    this.packagesError.set(false);

    this.packageService.getActive().subscribe({
      next: items => {
        this.packages.set(items ?? []);
        this.packagesLoading.set(false);
      },
      error: () => {
        this.packagesError.set(true);
        this.packagesLoading.set(false);
      }
    });
  }

  private buildNextSevenDays(): DayChipOption[] {
    const weekdays = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
    const result: DayChipOption[] = [];
    for (let i = 0; i < 7; i++) {
      const iso = this.formatEthiopiaDate(i);
      const [y, m, d] = iso.split('-').map(Number);
      const dt = new Date(Date.UTC(y, m - 1, d));
      result.push({
        iso,
        weekday: i === 0 ? 'Today' : weekdays[dt.getUTCDay()],
        dayNum: `${m}/${d}`
      });
    }
    return result;
  }

  private formatEthiopiaDate(offsetDays: number): string {
    const nowUtcMs = Date.now();
    const ethiopiaMs = nowUtcMs + 3 * 60 * 60 * 1000 + offsetDays * 24 * 60 * 60 * 1000;
    const d = new Date(ethiopiaMs);
    const y = d.getUTCFullYear();
    const m = String(d.getUTCMonth() + 1).padStart(2, '0');
    const day = String(d.getUTCDate()).padStart(2, '0');
    return `${y}-${m}-${day}`;
  }
}
