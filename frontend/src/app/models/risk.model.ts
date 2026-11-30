export const RISK_SEVERITIES = ['Low', 'Medium', 'High'] as const;

export type RiskSeverity = (typeof RISK_SEVERITIES)[number];

export const RISK_STATUSES = ['Open', 'Mitigated', 'Cancelled'] as const;

export type RiskStatus = (typeof RISK_STATUSES)[number];

export interface Risk {
  id: number;
  projectId: number;
  title: string;
  description: string;
  impact: string;
  severity: RiskSeverity;
  mitigation: string;
  status: RiskStatus;
  createdAt: string;
  updatedAt: string;
}

export interface RiskRequest {
  title: string;
  description: string;
  impact: string;
  severity: RiskSeverity;
  mitigation: string;
  status?: RiskStatus;
}
