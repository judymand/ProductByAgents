import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';
import { DiscussionSession, OpenQuestionDiscussion } from '../models/discussion.model';
import { DocumentLatestChanges, ProjectOpenQuestion, SpecificationDocument } from '../models/document.model';

@Injectable({ providedIn: 'root' })
export class DocumentService {
  private readonly http = inject(HttpClient);
  private readonly projectsUrl = `${environment.apiUrl}/api/projects`;

  getByProjectId(projectId: number): Observable<SpecificationDocument> {
    return this.http.get<SpecificationDocument>(`${this.projectsUrl}/${projectId}/document`);
  }

  getOpenQuestions(projectId: number): Observable<ProjectOpenQuestion[]> {
    return this.http.get<ProjectOpenQuestion[]>(`${this.projectsUrl}/${projectId}/open-questions`);
  }

  getLatestChanges(projectId: number): Observable<DocumentLatestChanges> {
    return this.http.get<DocumentLatestChanges>(`${this.projectsUrl}/${projectId}/document/changes/latest`);
  }

  generate(projectId: number): Observable<SpecificationDocument> {
    return this.http.post<SpecificationDocument>(`${this.projectsUrl}/${projectId}/document/generate`, {});
  }

  discussOpenQuestion(projectId: number, question?: string): Observable<OpenQuestionDiscussion> {
    return this.http.post<OpenQuestionDiscussion>(`${this.projectsUrl}/${projectId}/document/open-question`, {
      question: question ?? null,
    });
  }

  replyToDiscussion(projectId: number, message: string): Observable<OpenQuestionDiscussion> {
    return this.http.post<OpenQuestionDiscussion>(`${this.projectsUrl}/${projectId}/document/open-question/reply`, {
      message,
    });
  }

  getDiscussionSession(projectId: number): Observable<DiscussionSession> {
    return this.http.get<DiscussionSession>(`${this.projectsUrl}/${projectId}/document/open-question/session`);
  }
}
