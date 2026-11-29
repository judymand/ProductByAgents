import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';
import { UserStory, UserStoryRequest } from '../models/user-story.model';

@Injectable({ providedIn: 'root' })
export class UserStoriesService {
  private readonly http = inject(HttpClient);
  private readonly projectsUrl = `${environment.apiUrl}/api/projects`;

  list(projectId: number): Observable<UserStory[]> {
    return this.http.get<UserStory[]>(this.url(projectId));
  }

  create(projectId: number, request: UserStoryRequest): Observable<UserStory> {
    return this.http.post<UserStory>(this.url(projectId), request);
  }

  generate(projectId: number): Observable<UserStory[]> {
    return this.http.post<UserStory[]>(`${this.url(projectId)}/generate`, {});
  }

  update(projectId: number, id: number, request: UserStoryRequest): Observable<UserStory> {
    return this.http.put<UserStory>(`${this.url(projectId)}/${id}`, request);
  }

  private url(projectId: number): string {
    return `${this.projectsUrl}/${projectId}/user-stories`;
  }
}
