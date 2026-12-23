import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { AuthService } from '../auth/auth.service';

export interface FaceDescriptorItem {
  customerRecordId: number;
  fullName: string;
  phone: string;
  descriptor: number[];
  modelVersion: string;
  registeredAtUtc: string;
  updatedAtUtc: string | null;
}

export interface SaveFaceDescriptorResponse {
  customerRecordId: number;
  modelVersion: string;
  registeredAtUtc: string;
  updatedAtUtc: string | null;
  isUpdate: boolean;
}

export interface CustomerFaceStatus {
  hasFaceRegistered: boolean;
  hasActiveMembership: boolean;
}

@Injectable({ providedIn: 'root' })
export class FaceDescriptorService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  getAll(): Observable<FaceDescriptorItem[]> {
    return this.http.get<FaceDescriptorItem[]>('/api/reception/face-descriptors');
  }

  getMyFaceStatus(): Observable<CustomerFaceStatus> {
    return this.http.get<CustomerFaceStatus>('/api/customers/me/face-status');
  }

  save(
    customerRecordId: number,
    descriptor: number[],
    modelVersion = 'faceapi-tiny-128'
  ): Observable<SaveFaceDescriptorResponse> {
    return this.auth.withCsrf(
      this.http.put<SaveFaceDescriptorResponse>(
        `/api/reception/customers/${customerRecordId}/face-descriptor`,
        { descriptor, modelVersion }
      )
    );
  }

  delete(customerRecordId: number): Observable<void> {
    return this.auth.withCsrf(
      this.http.delete<void>(`/api/reception/customers/${customerRecordId}/face-descriptor`)
    );
  }
}
