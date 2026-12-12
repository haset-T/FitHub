import { DecimalPipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { ReceptionDashboard, ReceptionistService } from './receptionist.service';

@Component({
  selector: 'app-receptionist-overview',
  imports: [RouterLink, DecimalPipe],
  templateUrl: './receptionist-overview.html',
  styleUrl: './receptionist-overview.css'
})
export class ReceptionistOverview implements OnInit {
  private service = inject(ReceptionistService);

  protected readonly dashboard = signal<ReceptionDashboard | null>(null);
  protected readonly isLoading = signal(true);
  protected readonly errorMessage = signal('');

  ngOnInit() {
    this.loadDashboard();
  }

  protected loadDashboard() {
    this.isLoading.set(true);
    this.errorMessage.set('');

    this.service.getDashboard().subscribe({
      next: data => {
        this.dashboard.set(data);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set("We couldn't load dashboard summary. Please try again.");
        this.isLoading.set(false);
      }
    });
  }
}
