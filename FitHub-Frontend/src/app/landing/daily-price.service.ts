import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { catchError, of } from 'rxjs';

export interface DailyPriceDto {
  price: number;
}

@Injectable({ providedIn: 'root' })
export class DailyPriceService {
  private http = inject(HttpClient);

  getDailyPrice() {
    return this.http.get<DailyPriceDto>('/api/daily-price').pipe(
      catchError(() => of(null))
    );
  }
}
