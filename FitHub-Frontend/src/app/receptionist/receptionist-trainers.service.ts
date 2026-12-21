import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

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
}

@Injectable({ providedIn: 'root' })
export class ReceptionistTrainersService {
  private http = inject(HttpClient);
  private readonly baseUrl = '/api/reception/trainers';

  getTrainers(options: { search?: string; includeInactive?: boolean; limit?: number } = {}): Observable<ReceptionTrainer[]> {
    let params = new HttpParams();
    const search = options.search?.trim();
    if (search) {
      params = params.set('search', search);
    }
    if (options.includeInactive !== undefined) {
      params = params.set('includeInactive', String(options.includeInactive));
    }
    if (options.limit !== undefined) {
      params = params.set('limit', String(options.limit));
    }
    return this.http.get<ReceptionTrainer[]>(this.baseUrl, { params });
  }
}
