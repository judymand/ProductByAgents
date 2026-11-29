import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';
import { DiscussResponse } from '../models/discussion.model';
import {
  AgentConversation,
  CreatedProject,
  CreateProjectRequest,
  Project,
  ProjectGenerationStatus,
} from '../models/project.model';

@Injectable({ providedIn: 'root' })
export class ProjectsService {
  private readonly http = inject(HttpClient);
  private readonly projectsUrl = `${environment.apiUrl}/api/projects`;

  getAll(): Observable<Project[]> {
    return this.http.get<Project[]>(this.projectsUrl);
  }

  getById(id: number): Observable<Project> {
    return this.http.get<Project>(`${this.projectsUrl}/${id}`);
  }

  create(request: CreateProjectRequest): Observable<CreatedProject> {
    return this.http.post<CreatedProject>(this.projectsUrl, request);
  }

  conversations(projectId: number): Observable<AgentConversation[]> {
    return this.http.get<AgentConversation[]>(`${this.projectsUrl}/${projectId}/conversations`);
  }

  generationStatus(projectId: number): Observable<ProjectGenerationStatus> {
    return this.http.get<ProjectGenerationStatus>(`${this.projectsUrl}/${projectId}/generation`);
  }

  discuss(projectId: number, message: string): Observable<DiscussResponse> {
    return this.http.post<DiscussResponse>(`${this.projectsUrl}/${projectId}/discuss`, { message });
  }
}
