import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';

import { RISK_SEVERITIES, RISK_STATUSES, Risk, RiskSeverity, RiskStatus } from '../../../models/risk.model';
import { RisksService } from '../../../services/risks.service';

@Component({
  selector: 'app-risks',
  imports: [ReactiveFormsModule],
  templateUrl: './risks.component.html',
  styleUrl: './risks.component.css',
})
export class RisksComponent {
  private readonly risksService = inject(RisksService);
  private readonly formBuilder = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);
  private requestId = 0;

  readonly projectId = input.required<number>();
  readonly refresh = input(0);
  readonly severities = RISK_SEVERITIES;
  readonly statuses = RISK_STATUSES;

  readonly risks = signal<Risk[]>([]);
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
    impact: [''],
    severity: this.formBuilder.nonNullable.control<RiskSeverity>('Medium', Validators.required),
    mitigation: [''],
  });

  constructor() {
    effect(() => {
      this.projectId();
      this.refresh();
      untracked(() => this.loadRisks());
    });
  }

  loadRisks(): void {
    const projectId = this.projectId();
    const requestId = ++this.requestId;
    this.loading.set(true);
    this.loadError.set(null);

    this.risksService
      .list(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (risks) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.risks.set(risks);
          this.loading.set(false);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.risks.set([]);
          this.loadError.set(this.messageFrom(error));
          this.loading.set(false);
        },
      });
  }

  openForm(): void {
    this.form.reset({ title: '', description: '', impact: '', severity: 'Medium', mitigation: '' });
    this.saveError.set(null);
    this.generateNote.set(null);
    this.formOpen.set(true);
  }

  generateRisks(): void {
    if (this.generating() || this.loading()) {
      return;
    }

    const projectId = this.projectId();
    this.generating.set(true);
    this.generateError.set(null);
    this.generateNote.set(null);

    this.risksService
      .generate(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          if (created.length === 0) {
            this.generateNote.set('No new risks were found.');
          } else {
            this.risks.update((risks) => [...risks, ...created]);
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

  createRisk(): void {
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

    this.risksService
      .create(projectId, {
        title,
        description: this.form.controls.description.value.trim(),
        impact: this.form.controls.impact.value.trim(),
        severity: this.form.controls.severity.value,
        mitigation: this.form.controls.mitigation.value.trim(),
        status: 'Open',
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (risk) => {
          this.risks.update((risks) => [...risks, risk]);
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

  changeStatus(risk: Risk, event: Event): void {
    const select = event.target as HTMLSelectElement;
    const status = select.value as RiskStatus;
    if (status === risk.status || this.updatingId() !== null) {
      select.value = risk.status;
      return;
    }

    this.updatingId.set(risk.id);
    this.statusError.set(null);
    this.risks.update((risks) => risks.map((item) => (item.id === risk.id ? { ...item, status } : item)));

    this.risksService
      .update(this.projectId(), risk.id, {
        title: risk.title,
        description: risk.description,
        impact: risk.impact,
        severity: risk.severity,
        mitigation: risk.mitigation,
        status,
      })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (updated) => {
          this.risks.update((risks) => risks.map((item) => (item.id === updated.id ? updated : item)));
          this.updatingId.set(null);
        },
        error: (error: HttpErrorResponse) => {
          this.risks.update((risks) => risks.map((item) => (item.id === risk.id ? risk : item)));
          select.value = risk.status;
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
