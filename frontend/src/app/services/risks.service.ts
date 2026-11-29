import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';
import { Risk, RiskRequest } from '../models/risk.model';

@Injectable({ providedIn: 'root' })
export class RisksService {
  private readonly http = inject(HttpClient);
  private readonly projectsUrl = `${environment.apiUrl}/api/projects`;

  list(projectId: number): Observable<Risk[]> {
    return this.http.get<Risk[]>(this.url(projectId));
  }

  create(projectId: number, request: RiskRequest): Observable<Risk> {
    return this.http.post<Risk>(this.url(projectId), request);
  }

  generate(projectId: number): Observable<Risk[]> {
    return this.http.post<Risk[]>(`${this.url(projectId)}/generate`, {});
  }

  update(projectId: number, id: number, request: RiskRequest): Observable<Risk> {
    return this.http.put<Risk>(`${this.url(projectId)}/${id}`, request);
  }

  private url(projectId: number): string {
    return `${this.projectsUrl}/${projectId}/risks`;
  }
}
