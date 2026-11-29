export interface Project {
  id: number;
  name: string;
  description: string;
  createdAt: string;
  updatedAt: string;
}

export interface CreateProjectRequest {
  name: string;
  description: string;
}

export interface CreatedProject extends Project {
  specificationCreated: boolean;
}

export interface AgentConversationMessage {
  id: number;
  author: string;
  role: string;
  body: string;
  createdAt: string;
}

export interface AgentConversation {
  id: number;
  key: string;
  topic: string;
  createdAt: string;
  updatedAt: string;
  messages: AgentConversationMessage[];
}

export interface GenerationEvent {
  step: string;
  phase: string;
  actor: string;
  message: string;
}

export interface ProjectGenerationStatus {
  step: string;
  phase: string;
  finished: boolean;
  errors: string[];
  events: GenerationEvent[];
}
