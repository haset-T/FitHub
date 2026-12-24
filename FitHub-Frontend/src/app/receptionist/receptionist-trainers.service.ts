import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AuthService } from '../auth/auth.service';

export interface ReceptionTrainerShift {
  id: number;
  dayOfWeek: string;
  startTime: string;
  endTime: string;
}

export interface ReceptionTrainer {
  id: number;
  fullName: string;
  certification: string;
  yearsOfExperience: number;
  photoUrl: string | null;
  isActive: boolean;
  phoneNumber: string | null;
  shifts: ReceptionTrainerShift[];
  activeClientCount: number;
  upcomingClientCount: number;
  maxClients: number;
  busyThreshold: number;
  maxStartDaysAhead: number;
  gender?: string | null;
}

export interface ReceptionTrainerAssignment {
  id: number;
  customerRecordId: number;
  customerFullName: string;
  trainerProfileId: number;
  trainerFullName: string;
  trainerSpecialty: string;
  trainerIsActive: boolean;
  startDate: string;
  endDate: string | null;
  note: string | null;
  periodEndDate?: string | null;
}

export interface AssignTrainerRequest {
  customerRecordId: number;
  trainerProfileId: number;
  note: string | null;
  startDate?: string | null;
  confirmMembershipEndsBeforePeriod?: boolean;
}

export interface ChangeTrainerRequest {
  trainerProfileId: number;
  note: string | null;
}

export interface ReceptionTrainerQuery {
  search?: string;
  specialty?: string;
  dayOfWeek?: string;
  gender?: string;
  sort?: 'fewestClients' | '';
  includeInactive?: boolean;
  limit?: number;
}

@Injectable({ providedIn: 'root' })
export class ReceptionistTrainersService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);
  private readonly baseUrl = '/api/reception/trainers';

  getSpecialties(): Observable<string[]> {
    return this.http.get<string[]>(`${this.baseUrl}/specialties`);
  }

  getTrainers(options: ReceptionTrainerQuery = {}): Observable<ReceptionTrainer[]> {
    let params = new HttpParams();
    const search = options.search?.trim();
    if (search) {
      params = params.set('search', search);
    }
    const specialty = options.specialty?.trim();
    if (specialty) {
      params = params.set('specialty', specialty);
    }
    if (options.dayOfWeek) {
      params = params.set('dayOfWeek', options.dayOfWeek);
    }
    if (options.gender) {
      params = params.set('gender', options.gender);
    }
    if (options.sort) {
      params = params.set('sort', options.sort);
    }
    if (options.includeInactive !== undefined) {
      params = params.set('includeInactive', String(options.includeInactive));
    }
    if (options.limit !== undefined) {
      params = params.set('limit', String(options.limit));
    }
    return this.http.get<ReceptionTrainer[]>(this.baseUrl, { params });
  }

  getCustomerTrainer(customerId: number): Observable<ReceptionTrainerAssignment | null> {
    return this.http.get<ReceptionTrainerAssignment | null>(
      `/api/reception/customers/${customerId}/trainer`
    );
  }

  assignTrainer(request: AssignTrainerRequest): Observable<ReceptionTrainerAssignment> {
    return this.auth.withCsrf(
      this.http.post<ReceptionTrainerAssignment>('/api/reception/trainer-assignments', request)
    );
  }

  changeTrainer(
    customerId: number,
    request: ChangeTrainerRequest
  ): Observable<ReceptionTrainerAssignment> {
    return this.auth.withCsrf(
      this.http.put<ReceptionTrainerAssignment>(
        `/api/reception/customers/${customerId}/trainer`,
        request
      )
    );
  }

  endTrainer(customerId: number): Observable<void> {
    return this.auth.withCsrf(
      this.http.post<void>(`/api/reception/customers/${customerId}/trainer/end`, {})
    );
  }
}
