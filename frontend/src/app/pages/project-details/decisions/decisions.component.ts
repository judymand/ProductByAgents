import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { DECISION_STATUSES, Decision, DecisionStatus } from '../../../models/decision.model';
import { DecisionsService } from '../../../services/decisions.service';

@Component({
  selector: 'app-decisions',
  imports: [ReactiveFormsModule],
  templateUrl: './decisions.component.html',
  styleUrl: './decisions.component.css',
})
export class DecisionsComponent {
  private readonly decisionsService = inject(DecisionsService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private requestId = 0;

  readonly projectId = input.required<number>();
  readonly refresh = input(0);
  readonly statuses = DECISION_STATUSES;

  readonly decisions = signal<Decision[]>([]);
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

  readonly form = this.formBuilder.nonNullable.group({
    title: ['', [Validators.required, Validators.maxLength(200)]],
    description: [''],
  });

  constructor() {
    effect(() => {
      this.projectId();
      this.refresh();
      untracked(() => this.loadDecisions());
    });
  }

  loadDecisions(): void {
    const projectId = this.projectId();
    const requestId = ++this.requestId;
    this.loading.set(true);
    this.loadError.set(null);

    this.decisionsService
      .list(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (decisions) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.decisions.set(decisions);
          this.loading.set(false);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.decisions.set([]);
          this.loadError.set(this.messageFrom(error));
          this.loading.set(false);
        },
      });
  }

  openForm(): void {
    this.form.reset({ title: '', description: '' });
    this.saveError.set(null);
    this.generateNote.set(null);
    this.formOpen.set(true);
  }

  generateDecisions(): void {
    if (this.generating() || this.loading()) {
      return;
    }

    const projectId = this.projectId();
    this.generating.set(true);
    this.generateError.set(null);
    this.generateNote.set(null);

    this.decisionsService
      .generate(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          if (created.length === 0) {
            this.generateNote.set('No new decisions were found.');
          } else {
            this.decisions.update((decisions) => [...decisions, ...created]);
          }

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

  createDecision(): void {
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

    this.decisionsService
      .create(projectId, {
        title,
        description: this.form.controls.description.value.trim(),
        status: 'Proposed',
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (decision) => {
          this.decisions.update((decisions) => [...decisions, decision]);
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

  changeStatus(decision: Decision, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const status = select.value as DecisionStatus;
    if (status === decision.status || this.updatingId() !== null) {
      select.value = decision.status;
      return;
    }

    this.updatingId.set(decision.id);
    this.statusError.set(null);
    this.decisions.update((decisions) =>
      decisions.map((item) => (item.id === decision.id ? { ...item, status } : item)),
    );

    this.decisionsService
      .update(this.projectId(), decision.id, {
        title: decision.title,
        description: decision.description,
        status,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.decisions.update((decisions) =>
            decisions.map((item) => (item.id === updated.id ? updated : item)),
          );
          this.updatingId.set(null);
        },
        error: (error: HttpErrorResponse) => {
          this.decisions.update((decisions) =>
            decisions.map((item) => (item.id === decision.id ? decision : item)),
          );
          select.value = decision.status;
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
