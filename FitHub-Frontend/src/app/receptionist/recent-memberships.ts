import { Component, OnInit, inject, signal } from '@angular/core';

import { RecentMembership } from './recent-membership';
import { ReceptionistService } from './receptionist.service';
import { SellMembership } from './sell-membership';

const STATUS_LABELS: Record<number, string> = {
  0: 'Active',
  1: 'Expired',
  2: 'Cancelled',
  3: 'Scheduled'
};

@Component({
  selector: 'app-recent-memberships',
  imports: [SellMembership],
  templateUrl: './recent-memberships.html',
  styleUrl: './recent-memberships.css'
})
export class RecentMemberships implements OnInit {
  private service = inject(ReceptionistService);

  protected readonly pageSize = 10;
  protected readonly page = signal(1);
  protected readonly memberships = signal<RecentMembership[]>([]);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');
  protected readonly showSellModal = signal(false);

  ngOnInit() {
    this.loadPage(1);
  }

  protected statusLabel(status: number): string {
    return STATUS_LABELS[status] ?? 'Unknown';
  }

  protected previousPage() {
    if (this.page() > 1) {
      this.loadPage(this.page() - 1);
    }
  }

  protected nextPage() {
    if (this.memberships().length >= this.pageSize) {
      this.loadPage(this.page() + 1);
    }
  }

  protected refresh() {
    this.loadPage(this.page());
  }

  private loadPage(page: number) {
    this.isLoading.set(true);
    this.errorMessage.set('');

    this.service.getRecent(page, this.pageSize).subscribe({
      next: items => {
        this.page.set(page);
        this.memberships.set(items);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set("We couldn't load recent memberships. Please try again.");
        this.isLoading.set(false);
      }
    });
  }
}
