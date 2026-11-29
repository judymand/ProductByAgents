export type UsageCostType = 'InitialGeneration' | 'Discussion' | 'DocumentUpdate';

export interface UsageCost {
  id: number;
  projectId: number;
  type: UsageCostType;
  description: string;
  inputTokens: number;
  outputTokens: number;
  cost: number;
  createdAt: string;
}

export interface ProjectCosts {
  costs: UsageCost[];
  total: number;
}

export function formatUsd(cost: number): string {
  const rounded = Math.round((cost + Number.EPSILON) * 10000) / 10000;
  return rounded.toLocaleString('en-US', {
    style: 'currency',
    currency: 'USD',
    minimumFractionDigits: 2,
    maximumFractionDigits: 4,
  });
}
