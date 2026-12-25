import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { AuthService } from '../auth/auth.service';
import {
  MembershipRequestItem,
  ReceptionMembershipRequestsResponse,
  ReceptionTrainerRequestsResponse,
  TrainerRequestItem
} from '../customer/customer-data.service';

@Component({
  selector: 'app-membership-requests-page',
  imports: [DatePipe, DecimalPipe, FormsModule],
  template: `
    <div class="page-header">
      <div>
        <h1>Requests <span class="badge">{{ pendingCount() + trainerPendingCount() }} pending</span></h1>
        <p>Confirm desk payments (Cash or Bank Transfer) or reject pending membership and trainer requests.</p>
      </div>
    </div>

    <div style="display:flex;gap:8px;margin-bottom:14px;">
      <button
        type="button"
        [class.primary-btn]="activeTab() === 'membership'"
        (click)="switchTab('membership')"
      >
        Membership ({{ pendingCount() }})
      </button>
      <button
        type="button"
        [class.primary-btn]="activeTab() === 'trainer'"
        (click)="switchTab('trainer')"
      >
        Trainer ({{ trainerPendingCount() }})
      </button>
    </div>

    <div class="panel" style="margin-bottom:16px;display:flex;flex-wrap:wrap;gap:10px;align-items:center;">
      <input
        type="search"
        [(ngModel)]="search"
        placeholder="Search name, phone or reference..."
        style="flex:1;min-width:220px;"
        (keyup.enter)="load()"
      />
      <select [(ngModel)]="statusFilter" (change)="load()">
        <option value="">All statuses</option>
        <option value="Pending">Pending</option>
        <option value="Paid">Paid</option>
        <option value="Rejected">Rejected</option>
        <option value="Cancelled">Cancelled</option>
        <option value="Expired">Expired</option>
      </select>
      <button type="button" class="primary-btn" (click)="load()">Search</button>
    </div>

    @if (feedback()) {
      <p class="panel" style="color:var(--accent);margin-bottom:12px;" role="status">{{ feedback() }}</p>
    }
    @if (errorMsg()) {
      <p class="panel" style="color:var(--danger);margin-bottom:12px;" role="alert">{{ errorMsg() }}</p>
    }

    @if (loading()) {
      <div class="panel">Loading requests...</div>
    } @else if (activeTab() === 'membership') {
      @if (items().length === 0) {
        <div class="panel">No membership requests found.</div>
      } @else {
        <div class="panel" style="overflow-x:auto;">
          <table class="data-table">
            <thead>
              <tr>
                <th>Ref</th>
                <th>Customer</th>
                <th>Package</th>
                <th>Start</th>
                <th>Amount</th>
                <th>Status</th>
                <th>Expires</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              @for (r of items(); track r.id) {
                <tr>
                  <td><strong>{{ r.referenceCode }}</strong></td>
                  <td>{{ r.customerFullName }}<br /><small style="opacity:0.75;">{{ r.customerPhone }}</small></td>
                  <td>{{ r.packageName }}</td>
                  <td>{{ r.requestedStartDate | date: 'MMM d, y' }}</td>
                  <td><strong>{{ r.finalPrice | number: '1.2-2' }} {{ r.currency }}</strong></td>
                  <td><span class="badge">{{ r.status }}</span></td>
                  <td>{{ r.expiresAtUtc | date: 'MMM d, y' : '+0300' }}</td>
                  <td>
                    @if (r.status === 'Pending') {
                      <div style="display:flex;flex-wrap:wrap;gap:6px;align-items:center;">
                        <button type="button" class="primary-btn" [disabled]="busyId() === r.id" (click)="confirm(r.id, 'Cash')">
                          Cash
                        </button>
                        <button type="button" [disabled]="busyId() === r.id" (click)="confirm(r.id, 'BankTransfer')">
                          Bank
                        </button>
                        <button type="button" style="color:var(--danger);" [disabled]="busyId() === r.id" (click)="reject(r.id)">
                          Reject
                        </button>
                      </div>
                    } @else if (r.rejectionReason) {
                      <small>{{ r.rejectionReason }}</small>
                    } @else {
                      <span>—</span>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    } @else {
      @if (trainerItems().length === 0) {
        <div class="panel">No trainer requests found.</div>
      } @else {
        <div class="panel" style="overflow-x:auto;">
          <table class="data-table">
            <thead>
              <tr>
                <th>Ref</th>
                <th>Customer</th>
                <th>Trainer</th>
                <th>Period</th>
                <th>Fee</th>
                <th>Status</th>
                <th>Expires</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              @for (r of trainerItems(); track r.id) {
                <tr>
                  <td><strong>{{ r.referenceCode }}</strong></td>
                  <td>{{ r.customerFullName }}<br /><small style="opacity:0.75;">{{ r.customerPhone }}</small></td>
                  <td>{{ r.trainerFullName }}</td>
                  <td>{{ r.requestedStartDate | date: 'MMM d' }} &rarr; {{ r.periodEndDate | date: 'MMM d, y' }}</td>
                  <td><strong>{{ r.feeAmount | number: '1.2-2' }} {{ r.currency }}</strong></td>
                  <td><span class="badge">{{ r.status }}</span></td>
                  <td>{{ r.expiresAtUtc | date: 'MMM d, y' : '+0300' }}</td>
                  <td>
                    @if (r.status === 'Pending') {
                      <div style="display:flex;flex-wrap:wrap;gap:6px;align-items:center;">
                        <button type="button" class="primary-btn" [disabled]="busyId() === r.id" (click)="confirmTrainer(r.id, 'Cash')">
                          Cash
                        </button>
                        <button type="button" [disabled]="busyId() === r.id" (click)="confirmTrainer(r.id, 'BankTransfer')">
                          Bank
                        </button>
                        <button type="button" style="color:var(--danger);" [disabled]="busyId() === r.id" (click)="rejectTrainer(r.id)">
                          Reject
                        </button>
                      </div>
                    } @else if (r.rejectionReason) {
                      <small>{{ r.rejectionReason }}</small>
                    } @else {
                      <span>—</span>
                    }
                  </td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      }
    }
  `
})
export class MembershipRequestsPage implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);

  protected readonly activeTab = signal<'membership' | 'trainer'>('membership');
  protected readonly loading = signal(true);
  protected readonly pendingCount = signal(0);
  protected readonly trainerPendingCount = signal(0);
  protected readonly items = signal<MembershipRequestItem[]>([]);
  protected readonly trainerItems = signal<TrainerRequestItem[]>([]);
  protected readonly busyId = signal<number | null>(null);
  protected readonly feedback = signal('');
  protected readonly errorMsg = signal('');

  protected search = '';
  protected statusFilter = 'Pending';

  ngOnInit() {
    this.load();
  }

  protected switchTab(tab: 'membership' | 'trainer') {
    this.activeTab.set(tab);
    this.feedback.set('');
    this.errorMsg.set('');
    this.load();
  }

  protected load() {
    this.loading.set(true);
    const params = new URLSearchParams();
    if (this.search.trim()) params.set('search', this.search.trim());
    if (this.statusFilter) params.set('status', this.statusFilter);
    const qs = params.toString() ? `?${params.toString()}` : '';

    this.http.get<ReceptionMembershipRequestsResponse>(`/api/reception/membership-requests${qs}`).subscribe({
      next: res => {
        this.pendingCount.set(res.pendingCount ?? 0);
        this.items.set(res.items ?? []);
        if (this.activeTab() === 'membership') this.loading.set(false);
      },
      error: () => {
        this.errorMsg.set('Could not load membership requests.');
        this.loading.set(false);
      }
    });

    this.http.get<ReceptionTrainerRequestsResponse>(`/api/reception/trainer-requests${qs}`).subscribe({
      next: res => {
        this.trainerPendingCount.set(res.pendingCount ?? 0);
        this.trainerItems.set(res.items ?? []);
        if (this.activeTab() === 'trainer') this.loading.set(false);
      },
      error: () => {
        if (this.activeTab() === 'trainer') {
          this.errorMsg.set('Could not load trainer requests.');
          this.loading.set(false);
        }
      }
    });
  }

  protected confirm(id: number, paymentMethod: 'Cash' | 'BankTransfer') {
    if (this.busyId() !== null) return;
    this.busyId.set(id);
    this.feedback.set('');
    this.errorMsg.set('');

    this.auth
      .withCsrf(this.http.post<MembershipRequestItem>(`/api/reception/membership-requests/${id}/confirm`, { paymentMethod }))
      .subscribe({
        next: res => {
          this.busyId.set(null);
          this.feedback.set(`Confirmed ${res.referenceCode} (${paymentMethod}).`);
          this.load();
        },
        error: (err: HttpErrorResponse) => {
          this.busyId.set(null);
          this.errorMsg.set(err.error?.detail ?? 'Could not confirm request.');
        }
      });
  }

  protected reject(id: number) {
    if (this.busyId() !== null) return;
    const reason = window.prompt('Reason for rejecting this request (optional):') ?? '';
    this.busyId.set(id);
    this.feedback.set('');
    this.errorMsg.set('');

    this.auth
      .withCsrf(this.http.post<MembershipRequestItem>(`/api/reception/membership-requests/${id}/reject`, { reason }))
      .subscribe({
        next: res => {
          this.busyId.set(null);
          this.feedback.set(`Rejected ${res.referenceCode}.`);
          this.load();
        },
        error: (err: HttpErrorResponse) => {
          this.busyId.set(null);
          this.errorMsg.set(err.error?.detail ?? 'Could not reject request.');
        }
      });
  }

  protected confirmTrainer(id: number, paymentMethod: 'Cash' | 'BankTransfer') {
    if (this.busyId() !== null) return;
    this.busyId.set(id);
    this.feedback.set('');
    this.errorMsg.set('');

    this.auth
      .withCsrf(this.http.post<{ referenceCode: string }>(`/api/reception/trainer-requests/${id}/confirm`, { paymentMethod }))
      .subscribe({
        next: res => {
          this.busyId.set(null);
          this.feedback.set(`Confirmed trainer request ${res.referenceCode} (${paymentMethod}).`);
          this.load();
        },
        error: (err: HttpErrorResponse) => {
          this.busyId.set(null);
          this.errorMsg.set(err.error?.detail ?? 'Could not confirm trainer request.');
        }
      });
  }

  protected rejectTrainer(id: number) {
    if (this.busyId() !== null) return;
    const reason = window.prompt('Reason for rejecting this trainer request (optional):') ?? '';
    this.busyId.set(id);
    this.feedback.set('');
    this.errorMsg.set('');

    this.auth
      .withCsrf(this.http.post<{ referenceCode: string }>(`/api/reception/trainer-requests/${id}/reject`, { reason }))
      .subscribe({
        next: res => {
          this.busyId.set(null);
          this.feedback.set(`Rejected trainer request ${res.referenceCode}.`);
          this.load();
        },
        error: (err: HttpErrorResponse) => {
          this.busyId.set(null);
          this.errorMsg.set(err.error?.detail ?? 'Could not reject trainer request.');
        }
      });
  }
}
