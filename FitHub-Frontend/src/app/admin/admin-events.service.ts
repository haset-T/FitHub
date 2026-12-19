import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { AuthService } from '../auth/auth.service';

export type EventStatus = 'Upcoming' | 'Ongoing' | 'Ended' | 'Cancelled';

export interface AdminEventDto {
  id: number;
  title: string;
  description: string;
  place: string | null;
  startsAt: string;
  endsAt: string;
  startDate: string;
  startTime: string;
  endDate: string;
  endTime: string;
  status: EventStatus;
  canEdit: boolean;
  canCancel: boolean;
  canDelete: boolean;
  isCancelled: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveEventRequest {
  title: string;
  description: string;
  place: string | null;
  startDate: string;
  startTime: string;
  endDate: string;
  endTime: string;
}

@Injectable({ providedIn: 'root' })
export class AdminEventsService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  listAll() {
    return this.http.get<AdminEventDto[]>('/api/events/all');
  }

  create(request: SaveEventRequest) {
    return this.auth.withCsrf(
      this.http.post<AdminEventDto>('/api/events', request)
    );
  }

  update(id: number, request: SaveEventRequest) {
    return this.auth.withCsrf(
      this.http.put<AdminEventDto>(`/api/events/${id}`, request)
    );
  }

  cancel(id: number) {
    return this.auth.withCsrf(
      this.http.patch<AdminEventDto>(`/api/events/${id}/cancel`, {})
    );
  }

  delete(id: number) {
    return this.auth.withCsrf(
      this.http.delete<void>(`/api/events/${id}`)
    );
  }
}
