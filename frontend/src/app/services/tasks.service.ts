import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';
import { ProjectTask, TaskRequest } from '../models/task.model';

@Injectable({ providedIn: 'root' })
export class TasksService {
  private readonly http = inject(HttpClient);
  private readonly projectsUrl = `${environment.apiUrl}/api/projects`;

  list(projectId: number): Observable<ProjectTask[]> {
    return this.http.get<ProjectTask[]>(this.url(projectId));
  }

  create(projectId: number, request: TaskRequest): Observable<ProjectTask> {
    return this.http.post<ProjectTask>(this.url(projectId), request);
  }

  generate(projectId: number): Observable<ProjectTask[]> {
    return this.http.post<ProjectTask[]>(`${this.url(projectId)}/generate`, {});
  }

  update(projectId: number, id: number, request: TaskRequest): Observable<ProjectTask> {
    return this.http.put<ProjectTask>(`${this.url(projectId)}/${id}`, request);
  }

  private url(projectId: number): string {
    return `${this.projectsUrl}/${projectId}/tasks`;
  }
}
