export const DECISION_STATUSES = ['Proposed', 'Accepted', 'Rejected'] as const;

export type DecisionStatus = (typeof DECISION_STATUSES)[number];

export interface Decision {
  id: number;
  projectId: number;
  title: string;
  description: string;
  status: DecisionStatus;
  createdAt: string;
  updatedAt: string;
}

export interface DecisionRequest {
  title: string;
  description: string;
  status?: DecisionStatus;
}
