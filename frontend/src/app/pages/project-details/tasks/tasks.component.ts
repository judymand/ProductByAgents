import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { TASK_STATUSES, TASK_STATUS_LABELS, ProjectTask, TaskStatus } from '../../../models/task.model';
import { UserStory } from '../../../models/user-story.model';
import { TasksService } from '../../../services/tasks.service';
import { UserStoriesService } from '../../../services/user-stories.service';

@Component({
  selector: 'app-tasks',
  imports: [ReactiveFormsModule],
  templateUrl: './tasks.component.html',
  styleUrl: './tasks.component.css',
})
export class TasksComponent {
  private readonly tasksService = inject(TasksService);
  private readonly storiesService = inject(UserStoriesService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private requestId = 0;
  private storiesRequestId = 0;

  readonly projectId = input.required<number>();
  readonly refresh = input(0);
  readonly statuses = TASK_STATUSES;
  readonly statusLabels = TASK_STATUS_LABELS;

  readonly tasks = signal<ProjectTask[]>([]);
  readonly stories = signal<UserStory[]>([]);
  readonly loading = signal(true);
  readonly storiesLoading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly storiesError = signal<string | null>(null);
  readonly formOpen = signal(false);
  readonly saving = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly updatingId = signal<number | null>(null);
  readonly statusError = signal<string | null>(null);
  readonly generating = signal(false);
  readonly generateError = signal<string | null>(null);
  readonly generateNote = signal<string | null>(null);

  readonly form = this.formBuilder.group({
    title: this.formBuilder.nonNullable.control('', [Validators.required, Validators.maxLength(200)]),
    description: this.formBuilder.nonNullable.control(''),
    estimate: this.formBuilder.control<number | null>(null, [Validators.min(0)]),
    userStoryId: this.formBuilder.control<number | null>(null),
  });

  constructor() {
    effect(() => {
      this.projectId();
      this.refresh();
      untracked(() => {
        this.loadTasks();
        this.loadStories();
      });
    });
  }

  loadTasks(): void {
    const projectId = this.projectId();
    const requestId = ++this.requestId;
    this.loading.set(true);
    this.loadError.set(null);

    this.tasksService
      .list(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (tasks) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.tasks.set(tasks);
          this.loading.set(false);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.tasks.set([]);
          this.loadError.set(this.messageFrom(error));
          this.loading.set(false);
        },
      });
  }

  openForm(): void {
    this.form.reset({ title: '', description: '', estimate: null, userStoryId: null });
    this.saveError.set(null);
    this.generateNote.set(null);
    this.formOpen.set(true);
  }

  generateTasks(): void {
    if (this.generating() || this.loading()) {
      return;
    }

    const projectId = this.projectId();
    this.generating.set(true);
    this.generateError.set(null);
    this.generateNote.set(null);

    this.tasksService
      .generate(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.tasks.update((tasks) => [...tasks, ...created]);
          this.generateNote.set(created.length === 0 ? 'No new tasks were found.' : null);
          this.generating.set(false);
        },
        error: (error: HttpErrorResponse) => {
          this.generateError.set(this.messageFrom(error));
          this.generating.set(false);
        },
      });
  }

  closeForm(): void {
    if (this.saving()) {
      return;
    }

    this.formOpen.set(false);
    this.saveError.set(null);
  }

  createTask(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const title = this.form.controls.title.value.trim();
    if (!title) {
      this.form.controls.title.setErrors({ required: true });
      return;
    }

    const projectId = this.projectId();
    this.saving.set(true);
    this.saveError.set(null);
    this.form.disable();

    this.tasksService
      .create(projectId, {
        title,
        description: this.form.controls.description.value.trim(),
        estimate: this.form.controls.estimate.value,
        userStoryId: this.form.controls.userStoryId.value,
        status: 'Todo',
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (task) => {
          this.tasks.update((tasks) => [...tasks, task]);
          this.saving.set(false);
          this.form.enable();
          this.formOpen.set(false);
        },
        error: (error: HttpErrorResponse) => {
          this.saveError.set(this.messageFrom(error));
          this.saving.set(false);
          this.form.enable();
        },
      });
  }

  changeStatus(task: ProjectTask, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const status = select.value as TaskStatus;
    if (status === task.status || this.updatingId() !== null) {
      select.value = task.status;
      return;
    }

    this.updatingId.set(task.id);
    this.statusError.set(null);
    this.tasks.update((tasks) => tasks.map((item) => (item.id === task.id ? { ...item, status } : item)));

    this.tasksService
      .update(this.projectId(), task.id, {
        title: task.title,
        description: task.description,
        status,
        estimate: task.estimate,
        userStoryId: task.userStoryId,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.tasks.update((tasks) => tasks.map((item) => (item.id === updated.id ? updated : item)));
          this.updatingId.set(null);
        },
        error: (error: HttpErrorResponse) => {
          this.tasks.update((tasks) => tasks.map((item) => (item.id === task.id ? task : item)));
          select.value = task.status;
          this.statusError.set(this.messageFrom(error));
          this.updatingId.set(null);
        },
      });
  }

  storyTitle(userStoryId: number | null): string | null {
    if (userStoryId === null) {
      return null;
    }

    return this.stories().find((story) => story.id === userStoryId)?.title ?? `Story #${userStoryId}`;
  }

  estimateLabel(estimate: number | null): string {
    return estimate === null ? 'No estimate' : String(estimate);
  }

  titleError(): string | null {
    const control = this.form.controls.title;
    if (!control.touched || control.valid) {
      return null;
    }

    if (control.hasError('required')) {
      return 'Title is required.';
    }

    if (control.hasError('maxlength')) {
      return 'Title must be 200 characters or fewer.';
    }

    return null;
  }

  estimateError(): string | null {
    const control = this.form.controls.estimate;
    if (!control.touched || control.valid) {
      return null;
    }

    if (control.hasError('min')) {
      return 'Estimate must be zero or greater.';
    }

    return null;
  }

  private loadStories(): void {
    const projectId = this.projectId();
    const requestId = ++this.storiesRequestId;
    this.storiesLoading.set(true);
    this.storiesError.set(null);

    this.storiesService
      .list(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (stories) => {
          if (requestId !== this.storiesRequestId) {
            return;
          }

          this.stories.set(stories);
          this.storiesLoading.set(false);
        },
        error: () => {
          if (requestId !== this.storiesRequestId) {
            return;
          }

          this.stories.set([]);
          this.storiesError.set('User stories could not be loaded. You can still add a task without one.');
          this.storiesLoading.set(false);
        },
      });
  }

  private messageFrom(error: HttpErrorResponse): string {
    if (error.status === 0) {
      return 'Cannot reach the API. Start the backend at http://localhost:5080 and try again.';
    }

    if (error.status === 404) {
      return 'This project was not found.';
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
