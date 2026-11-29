import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';
import { Decision, DecisionRequest } from '../models/decision.model';

@Injectable({ providedIn: 'root' })
export class DecisionsService {
  private readonly http = inject(HttpClient);
  private readonly projectsUrl = `${environment.apiUrl}/api/projects`;

  list(projectId: number): Observable<Decision[]> {
    return this.http.get<Decision[]>(this.url(projectId));
  }

  create(projectId: number, request: DecisionRequest): Observable<Decision> {
    return this.http.post<Decision>(this.url(projectId), request);
  }

  generate(projectId: number): Observable<Decision[]> {
    return this.http.post<Decision[]>(`${this.url(projectId)}/generate`, {});
  }

  update(projectId: number, id: number, request: DecisionRequest): Observable<Decision> {
    return this.http.put<Decision>(`${this.url(projectId)}/${id}`, request);
  }

  private url(projectId: number): string {
    return `${this.projectsUrl}/${projectId}/decisions`;
  }
}
