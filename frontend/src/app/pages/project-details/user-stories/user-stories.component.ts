import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { USER_STORY_STATUSES, UserStory, UserStoryStatus } from '../../../models/user-story.model';
import { UserStoriesService } from '../../../services/user-stories.service';

@Component({
  selector: 'app-user-stories',
  imports: [ReactiveFormsModule],
  templateUrl: './user-stories.component.html',
  styleUrl: './user-stories.component.css',
})
export class UserStoriesComponent {
  private readonly storiesService = inject(UserStoriesService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private requestId = 0;

  readonly projectId = input.required<number>();
  readonly refresh = input(0);
  readonly statuses = USER_STORY_STATUSES;

  readonly stories = signal<UserStory[]>([]);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly formOpen = signal(false);
  readonly saving = signal(false);
  readonly saveError = signal<string | null>(null);
  readonly updatingId = signal<number | null>(null);
  readonly statusError = signal<string | null>(null);
  readonly generating = signal(false);
  readonly generateError = signal<string | null>(null);
  readonly generateNote = signal<string | null>(null);

  constructor() {
    effect(() => {
      this.projectId();
      this.refresh();
      untracked(() => this.loadStories());
    });
  }

  readonly form = this.formBuilder.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    description: [''],
    acceptanceCriteria: [''],
  });

  loadStories(): void {
    const projectId = this.projectId();
    const requestId = ++this.requestId;
    this.loading.set(true);
    this.loadError.set(null);

    this.storiesService
      .list(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (stories) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.stories.set(stories);
          this.loading.set(false);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.stories.set([]);
          this.loadError.set(this.messageFrom(error));
          this.loading.set(false);
        },
      });
  }

  openForm(): void {
    this.form.reset({ title: '', description: '', acceptanceCriteria: '' });
    this.saveError.set(null);
    this.generateNote.set(null);
    this.formOpen.set(true);
  }

  generateStories(): void {
    if (this.generating() || this.loading()) {
      return;
    }

    const projectId = this.projectId();
    this.generating.set(true);
    this.generateError.set(null);
    this.generateNote.set(null);

    this.storiesService
      .generate(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.stories.update((stories) => [...stories, ...created]);
          this.generateNote.set(
            created.length === 0 ? 'No new user stories were found.' : null,
          );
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

  createStory(): void {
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

    this.storiesService
      .create(projectId, {
        title,
        description: this.form.controls.description.value.trim(),
        acceptanceCriteria: this.form.controls.acceptanceCriteria.value.trim(),
        status: 'Draft',
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (story) => {
          this.stories.update((stories) => [...stories, story]);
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

  changeStatus(story: UserStory, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const status = select.value as UserStoryStatus;
    if (status === story.status || this.updatingId() !== null) {
      select.value = story.status;
      return;
    }

    this.updatingId.set(story.id);
    this.statusError.set(null);

    this.storiesService
      .update(this.projectId(), story.id, {
        title: story.title,
        description: story.description,
        acceptanceCriteria: story.acceptanceCriteria,
        status,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.stories.update((stories) => stories.map((item) => (item.id === updated.id ? updated : item)));
          this.updatingId.set(null);
        },
        error: (error: HttpErrorResponse) => {
          select.value = story.status;
          this.statusError.set(this.messageFrom(error));
          this.updatingId.set(null);
        },
      });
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
