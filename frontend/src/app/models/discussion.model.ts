import { ProjectOpenQuestion, SpecificationDocument } from './document.model';

export interface DiscussResponse {
  agent: string;
  role: string;
  message: string;
}

export interface OpenQuestionDiscussion {
  question: string;
  rounds: number;
  stoppedBecause: string;
  waitingForUser: boolean;
  messages: DiscussResponse[];
  document: SpecificationDocument;
  openQuestions: ProjectOpenQuestion[];
  discussionCost: number | null;
}

export interface DiscussionSession {
  question: string;
  waitingForUser: boolean;
  messages: DiscussResponse[];
}
