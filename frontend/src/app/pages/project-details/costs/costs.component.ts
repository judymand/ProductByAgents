import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, input, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';

import { formatUsd, UsageCost, UsageCostType } from '../../../models/usage-cost.model';
import { CostsService } from '../../../services/costs.service';

interface CostGroup {
  title: string;
  type: UsageCostType;
  items: UsageCost[];
  total: number;
}

@Component({
  selector: 'app-costs',
  imports: [DatePipe],
  templateUrl: './costs.component.html',
  styleUrl: './costs.component.css',
})
export class CostsComponent implements OnInit {
  private readonly costsService = inject(CostsService);
  private readonly destroyRef = inject(DestroyRef);
  private requestId = 0;

  readonly projectId = input.required<number>();
  readonly costs = signal<UsageCost[]>([]);
  readonly total = signal(0);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);

  ngOnInit(): void {
    this.loadCosts();
  }

  loadCosts(): void {
    const projectId = this.projectId();
    const requestId = ++this.requestId;
    this.loading.set(true);
    this.loadError.set(null);

    this.costsService
      .list(projectId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.costs.set(result.costs ?? []);
          this.total.set(result.total ?? 0);
          this.loading.set(false);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.requestId) {
            return;
          }

          this.costs.set([]);
          this.total.set(0);
          this.loadError.set(this.messageFrom(error));
          this.loading.set(false);
        },
      });
  }

  groups(): CostGroup[] {
    const items = this.costs();
    return [
      this.group('Initial generation', 'InitialGeneration', items),
      this.group('Discussions', 'Discussion', items),
      this.group('Document updates', 'DocumentUpdate', items),
    ];
  }

  money(cost: number): string {
    return formatUsd(cost);
  }

  tokens(value: number): string {
    return value.toLocaleString('en-US');
  }

  private group(title: string, type: UsageCostType, items: UsageCost[]): CostGroup {
    const matching = items.filter((item) => item.type === type);
    const total = matching.reduce((sum, item) => sum + item.cost, 0);
    return { title, type, items: matching, total };
  }

  private messageFrom(error: HttpErrorResponse): string {
    if (error.status === 0) {
      return 'Cannot reach the API. Start the backend at http://localhost:5080 and try again.';
    }

    if (error.status === 404) {
      return 'This project was not found.';
    }

    const body = error.error as { title?: string; detail?: string } | null;
    return body?.detail || body?.title || 'Something went wrong. Please try again.';
  }
}
