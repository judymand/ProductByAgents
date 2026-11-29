import { Routes } from '@angular/router';

import { ProjectDetailsComponent } from './pages/project-details/project-details.component';
import { ProjectsPageComponent } from './pages/projects/projects-page.component';

export const routes: Routes = [
  { path: '', component: ProjectsPageComponent },
  { path: 'projects/:id', component: ProjectDetailsComponent },
  { path: '**', redirectTo: '' },
];
