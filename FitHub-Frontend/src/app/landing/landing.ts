import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from '../auth/auth.service';
import { MembershipPackage } from '../membership-packages/membership-package';
import { MembershipPackageService } from '../membership-packages/membership-package.service';
import { ThemeService } from '../theme/theme.service';
import { DailyPriceService } from './daily-price.service';
import { GYM_INFO } from './gym-info.config';

interface FaqItem {
  question: string;
  answer: string;
}

@Component({
  selector: 'app-landing',
  imports: [RouterLink],
  templateUrl: './landing.html',
  styleUrl: './landing.css'
})
export class Landing implements OnInit {
  protected readonly auth = inject(AuthService);
  protected readonly themes = inject(ThemeService);
  private readonly packageService = inject(MembershipPackageService);
  private readonly dailyPriceService = inject(DailyPriceService);
  private readonly router = inject(Router);

  protected readonly gymInfo = GYM_INFO;
  protected readonly hasContactInfo = Boolean(
    GYM_INFO.phone.trim() || GYM_INFO.address.trim() || GYM_INFO.openingHours.trim()
  );

  protected readonly packages = signal<MembershipPackage[]>([]);
  protected readonly packagesLoading = signal(true);
  protected readonly packagesError = signal(false);
  protected readonly dailyPrice = signal<number | null>(null);
  protected readonly openFaqIndex = signal<number | null>(0);

  protected readonly isStaff = computed(
    () => this.auth.isReceptionist() || this.auth.isAdmin()
  );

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

  ngOnInit() {
    this.loadPackages();
    this.dailyPriceService.getDailyPrice().subscribe(res => {
      this.dailyPrice.set(res ? res.price : null);
    });
  }

  protected loadPackages() {
    this.packagesLoading.set(true);
    this.packagesError.set(false);

    this.packageService.getActive().subscribe({
      next: items => {
        this.packages.set(items);
        this.packagesLoading.set(false);
      },
      error: () => {
        this.packagesError.set(true);
        this.packagesLoading.set(false);
      }
    });
  }

  protected isHighlightedPackage(index: number, total: number): boolean {
    if (total === 0) return false;
    return index === Math.floor(total / 2);
  }

  protected toggleFaq(index: number) {
    this.openFaqIndex.set(this.openFaqIndex() === index ? null : index);
  }

  protected scrollTo(sectionId: string, event?: Event) {
    event?.preventDefault();
    const el = document.getElementById(sectionId);
    if (el) {
      el.scrollIntoView({ behavior: 'auto', block: 'start' });
    }
  }

  protected logOut() {
    this.auth.logout().subscribe({
      next: () => this.router.navigateByUrl('/')
    });
  }
}
