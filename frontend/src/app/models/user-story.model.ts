export const USER_STORY_STATUSES = ['Draft', 'Ready', 'Done', 'Cancelled'] as const;

export type UserStoryStatus = (typeof USER_STORY_STATUSES)[number];

export interface UserStory {
  id: number;
  projectId: number;
  title: string;
  description: string;
  acceptanceCriteria: string;
  status: UserStoryStatus;
  createdAt: string;
  updatedAt: string;
}

export interface UserStoryRequest {
  title: string;
  description: string;
  acceptanceCriteria: string;
  status?: UserStoryStatus;
}
