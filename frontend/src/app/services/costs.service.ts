import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../environments/environment';
import { ProjectCosts } from '../models/usage-cost.model';

@Injectable({ providedIn: 'root' })
export class CostsService {
  private readonly http = inject(HttpClient);
  private readonly projectsUrl = `${environment.apiUrl}/api/projects`;

  list(projectId: number): Observable<ProjectCosts> {
    return this.http.get<ProjectCosts>(`${this.projectsUrl}/${projectId}/costs`);
  }
}
