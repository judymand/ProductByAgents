export const TASK_STATUSES = ['Todo', 'InProgress', 'Done', 'Cancelled'] as const;

export type TaskStatus = (typeof TASK_STATUSES)[number];

export const TASK_STATUS_LABELS: Record<TaskStatus, string> = {
  Todo: 'Todo',
  InProgress: 'In Progress',
  Done: 'Done',
  Cancelled: 'Cancelled',
};

export interface ProjectTask {
  id: number;
  projectId: number;
  userStoryId: number | null;
  title: string;
  description: string;
  status: TaskStatus;
  estimate: number | null;
  createdAt: string;
  updatedAt: string;
}

export interface TaskRequest {
  title: string;
  description: string;
  status?: TaskStatus;
  estimate?: number | null;
  userStoryId?: number | null;
}
