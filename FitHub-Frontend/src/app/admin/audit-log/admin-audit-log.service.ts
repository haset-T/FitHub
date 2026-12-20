import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';

export interface AdminAuditLogItemDto {
  id: number;
  occurredAt: string;
  actorName: string;
  actorRole: string;
  action: string;
  targetType: string;
  targetId: string;
  details: string;
}

export interface AdminAuditLogActorOptionDto {
  id: string;
  name: string;
  role: string;
}

export interface AdminAuditLogActionCountDto {
  action: string;
  count: number;
}

export interface AdminAuditLogSummaryDto {
  totalActions: number;
  activeStaff: number;
  byAction: AdminAuditLogActionCountDto[];
}

export interface AdminAuditLogFiltersDto {
  actions: string[];
  staff: AdminAuditLogActorOptionDto[];
  roles: string[];
  targetTypes: string[];
}

export interface AdminAuditLogResponseDto {
  fromDate: string;
  toDate: string;
  todayEthiopia: string;
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
  items: AdminAuditLogItemDto[];
  summary: AdminAuditLogSummaryDto;
  filters: AdminAuditLogFiltersDto;
}

export interface AdminAuditLogQueryParams {
  fromDate?: string;
  toDate?: string;
  action?: string;
  actorUserId?: string;
  role?: string;
  targetType?: string;
  search?: string;
  page: number;
  pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class AdminAuditLogService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/admin/audit-logs';

  getAuditLogs(query: AdminAuditLogQueryParams) {
    const params = this.buildParams(query, true);
    return this.http.get<AdminAuditLogResponseDto>(this.baseUrl, {
      params,
      headers: { 'Cache-Control': 'no-store' }
    });
  }

  exportCsv(query: Omit<AdminAuditLogQueryParams, 'page' | 'pageSize'>) {
    const params = this.buildParams({ ...query, page: 1, pageSize: 25 }, false);
    return this.http.get(`${this.baseUrl}/export`, {
      params,
      responseType: 'blob',
      observe: 'response',
      headers: { 'Cache-Control': 'no-store' }
    });
  }

  private buildParams(query: AdminAuditLogQueryParams, includePaging: boolean): HttpParams {
    let params = new HttpParams();
    if (query.fromDate) {
      params = params.set('fromDate', query.fromDate);
    }
    if (query.toDate) {
      params = params.set('toDate', query.toDate);
    }
    if (query.action) {
      params = params.set('action', query.action);
    }
    if (query.actorUserId) {
      params = params.set('actorUserId', query.actorUserId);
    }
    if (query.role) {
      params = params.set('role', query.role);
    }
    if (query.targetType) {
      params = params.set('targetType', query.targetType);
    }
    if (query.search && query.search.trim()) {
      params = params.set('search', query.search.trim());
    }
    if (includePaging) {
      params = params.set('page', query.page).set('pageSize', query.pageSize);
    }
    return params;
  }
}
