import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, HostListener, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Project } from '../../models/project.model';
import { ProjectsService } from '../../services/projects.service';

@Component({
  selector: 'app-projects-page',
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './projects-page.component.html',
  styleUrl: './projects-page.component.css',
})
export class ProjectsPageComponent implements OnInit {
  private readonly projectsService = inject(ProjectsService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  readonly projects = signal<Project[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly dialogOpen = signal(false);
  readonly saving = signal(false);
  readonly saveError = signal<string | null>(null);

  readonly form = this.formBuilder.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    description: ['', [Validators.maxLength(4000)]],
  });

  ngOnInit(): void {
    this.loadProjects();
  }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (this.dialogOpen() && !this.saving()) {
      this.closeDialog();
    }
  }

  loadProjects(): void {
    this.loading.set(true);
    this.loadError.set(null);

    this.projectsService.getAll().subscribe({
      next: (projects) => {
        this.projects.set(projects);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.loadError.set(this.messageFrom(error));
        this.loading.set(false);
      },
    });
  }

  openDialog(): void {
    this.form.reset({ name: '', description: '' });
    this.saveError.set(null);
    this.dialogOpen.set(true);
  }

  closeDialog(): void {
    if (this.saving()) {
      return;
    }

    this.dialogOpen.set(false);
  }

  createProject(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const name = this.form.controls.name.value.trim();
    const description = this.form.controls.description.value.trim();

    if (!name) {
      this.form.controls.name.setErrors({ required: true });
      return;
    }

    this.saving.set(true);
    this.saveError.set(null);

    this.projectsService
      .create({ name, description })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (project) => {
          this.projects.update((projects) => [project, ...projects]);
          this.dialogOpen.set(false);
          this.saving.set(false);
          void this.router.navigate(['/projects', project.id]);
        },
        error: (error: HttpErrorResponse) => {
          this.saveError.set(this.messageFrom(error));
          this.saving.set(false);
        },
      });
  }

  nameError(): string | null {
    const control = this.form.controls.name;
    if (!control.touched || control.valid) {
      return null;
    }

    if (control.hasError('required')) {
      return 'Name is required.';
    }

    if (control.hasError('maxlength')) {
      return 'Name must be 200 characters or fewer.';
    }

    return null;
  }

  private messageFrom(error: HttpErrorResponse): string {
    if (error.status === 0) {
      return 'Cannot reach the API. Start the backend at http://localhost:5080 and try again.';
    }

    const body = error.error as { title?: string; detail?: string; errors?: Record<string, string[]> } | null;
    const validationMessages = body?.errors
      ? Object.values(body.errors).flat().filter((message) => !!message)
      : [];

    if (validationMessages.length > 0) {
      return validationMessages.join(' ');
    }

    return body?.detail || body?.title || 'Something went wrong. Please try again.';
  }
}
