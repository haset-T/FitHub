import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

import { AuthService } from '../auth/auth.service';

export type MuscleGroup = 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7;

export const MUSCLE_GROUP_OPTIONS: { value: MuscleGroup; label: string }[] = [
  { value: 0, label: 'Chest' },
  { value: 1, label: 'Back' },
  { value: 2, label: 'Legs' },
  { value: 3, label: 'Shoulders' },
  { value: 4, label: 'Arms' },
  { value: 5, label: 'Core' },
  { value: 6, label: 'Cardio' },
  { value: 7, label: 'Full Body' }
];

export interface AdminMachineDto {
  id: number;
  name: string;
  muscleGroup: MuscleGroup;
  shortDescription: string;
  howToUseSteps: string;
  youTubeUrl: string | null;
  hasUploadedVideo: boolean;
  videoContentType: string | null;
  videoSizeBytes: number | null;
  hasImage: boolean;
  imageContentType: string | null;
  imageSizeBytes: number | null;
  isActive: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface SaveMachineRequest {
  name: string;
  muscleGroup: MuscleGroup;
  shortDescription: string;
  howToUseSteps: string;
  youTubeUrl: string | null;
}

@Injectable({ providedIn: 'root' })
export class AdminMachinesService {
  private http = inject(HttpClient);
  private auth = inject(AuthService);

  listAll() {
    return this.http.get<AdminMachineDto[]>('/api/machines/all');
  }

  create(request: SaveMachineRequest) {
    return this.auth.withCsrf(
      this.http.post<AdminMachineDto>('/api/machines', request)
    );
  }

  update(id: number, request: SaveMachineRequest) {
    return this.auth.withCsrf(
      this.http.put<AdminMachineDto>(`/api/machines/${id}`, request)
    );
  }

  deactivate(id: number) {
    return this.auth.withCsrf(
      this.http.patch<AdminMachineDto>(`/api/machines/${id}/deactivate`, {})
    );
  }

  reactivate(id: number) {
    return this.auth.withCsrf(
      this.http.patch<AdminMachineDto>(`/api/machines/${id}/reactivate`, {})
    );
  }

  uploadVideo(id: number, file: File) {
    const formData = new FormData();
    formData.append('file', file);
    return this.auth.withCsrf(
      this.http.post<AdminMachineDto>(`/api/machines/${id}/video`, formData)
    );
  }

  removeVideo(id: number) {
    return this.auth.withCsrf(
      this.http.delete<AdminMachineDto>(`/api/machines/${id}/video`)
    );
  }

  uploadImage(id: number, file: File) {
    const formData = new FormData();
    formData.append('file', file);
    return this.auth.withCsrf(
      this.http.post<AdminMachineDto>(`/api/machines/${id}/image`, formData)
    );
  }

  removeImage(id: number) {
    return this.auth.withCsrf(
      this.http.delete<AdminMachineDto>(`/api/machines/${id}/image`)
    );
  }
}
