import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, ElementRef, inject, OnInit, signal, ViewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { catchError, map, of, Subscription, switchMap, takeWhile, timer } from 'rxjs';

import { DiscussResponse, OpenQuestionDiscussion } from '../../models/discussion.model';
import { formatUsd } from '../../models/usage-cost.model';
import { hasVisibleChanges, renderDocumentDiff } from '../../models/document-diff';
import {
  DocumentLatestChanges,
  documentMarkdown,
  OpenQuestionStatus,
  ProjectOpenQuestion,
  questionsMatch,
  SpecificationDocument,
} from '../../models/document.model';
import {
  AgentConversation,
  GenerationEvent,
  Project,
  ProjectGenerationStatus,
} from '../../models/project.model';
import { MarkdownPipe } from '../../pipes/markdown.pipe';
import { DocumentService } from '../../services/document.service';
import { ProjectsService } from '../../services/projects.service';
import { CostsComponent } from './costs/costs.component';
import { DecisionsComponent } from './decisions/decisions.component';
import { RisksComponent } from './risks/risks.component';
import { TasksComponent } from './tasks/tasks.component';
import { UserStoriesComponent } from './user-stories/user-stories.component';

interface ListedQuestion {
  id: number;
  text: string;
  status: OpenQuestionStatus;
  indicator: 'new' | 'discussed' | 'needs input';
}

interface ChatMessage {
  id: number;
  author: string;
  role: string;
  content: string;
  own: boolean;
}

type ProjectTab =
  | 'discussion'
  | 'conversations'
  | 'specification'
  | 'stories'
  | 'tasks'
  | 'risks'
  | 'decisions'
  | 'costs';

@Component({
  selector: 'app-project-details',
  imports: [DatePipe, RouterLink, MarkdownPipe, UserStoriesComponent, TasksComponent, RisksComponent, DecisionsComponent, CostsComponent],
  templateUrl: './project-details.component.html',
  styleUrl: './project-details.component.css',
})
export class ProjectDetailsComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly projectsService = inject(ProjectsService);
  private readonly documentService = inject(DocumentService);
  private nextMessageId = 2;
  private documentRequestId = 0;
  private questionsRequestId = 0;
  private changesRequestId = 0;
  private actionId = 0;

  @ViewChild('thread') private thread?: ElementRef<HTMLElement>;

  readonly tabs: readonly { id: ProjectTab; label: string }[] = [
    { id: 'discussion', label: 'Discussion' },
    { id: 'conversations', label: 'Conversations' },
    { id: 'specification', label: 'Specification' },
    { id: 'stories', label: 'User Stories' },
    { id: 'tasks', label: 'Tasks' },
    { id: 'risks', label: 'Risks' },
    { id: 'decisions', label: 'Decisions' },
    { id: 'costs', label: 'Costs' },
  ];

  readonly activeTab = signal<ProjectTab>('discussion');
  readonly project = signal<Project | null>(null);
  readonly projectId = signal<number | null>(null);
  readonly loading = signal(true);
  readonly loadError = signal<string | null>(null);
  readonly document = signal<SpecificationDocument | null>(null);
  readonly documentLoading = signal(false);
  readonly documentError = signal<string | null>(null);
  readonly questionItems = signal<ProjectOpenQuestion[]>([]);
  readonly questionsError = signal<string | null>(null);
  readonly showingChanges = signal(false);
  readonly changesLoading = signal(false);
  readonly changesNote = signal<string | null>(null);
  readonly latestChanges = signal<DocumentLatestChanges | null>(null);
  readonly draft = signal('');
  readonly sending = signal(false);
  readonly waitingForUser = signal(false);
  readonly activeQuestion = signal<string | null>(null);
  readonly lastQuestion = signal<string | null>(null);
  readonly pendingLabel = signal('Agent is responding…');
  readonly sendError = signal<string | null>(null);
  readonly messages = signal<ChatMessage[]>([this.welcomeMessage()]);
  readonly generation = signal<ProjectGenerationStatus | null>(null);
  readonly conversations = signal<AgentConversation[]>([]);
  readonly conversationsError = signal<string | null>(null);
  readonly selectedConversationId = signal<number | null>(null);
  private followBuild = true;
  readonly storyRefresh = signal(0);
  readonly taskRefresh = signal(0);
  readonly riskRefresh = signal(0);
  readonly decisionRefresh = signal(0);
  private savedCounts = new Map<string, number>();
  private generationSub: Subscription | null = null;

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((params) => {
      const id = Number(params.get('id'));
      if (!Number.isInteger(id) || id <= 0) {
        this.projectId.set(null);
        this.project.set(null);
        this.loadError.set('This project link is not valid.');
        this.loading.set(false);
        return;
      }

      this.loadProject(id);
    });
  }

  loadProject(id: number): void {
    const action = ++this.actionId;
    this.projectId.set(id);
    this.activeTab.set('discussion');
    this.loading.set(true);
    this.loadError.set(null);
    this.project.set(null);
    this.resetConversation();
    this.questionItems.set([]);
    this.questionsError.set(null);
    this.loadDocument(id);
    this.loadQuestions(id);
    this.loadDiscussion(id, action);

    this.savedCounts = new Map();
    this.storyRefresh.set(0);
    this.taskRefresh.set(0);
    this.riskRefresh.set(0);
    this.decisionRefresh.set(0);
    this.followBuild = true;
    this.conversations.set([]);
    this.conversationsError.set(null);
    this.selectedConversationId.set(null);
    this.generation.set(null);
    this.loadConversations(id);
    this.watchGeneration(id);

    this.projectsService.getById(id).subscribe({
      next: (project) => {
        if (this.projectId() !== id) {
          return;
        }

        this.project.set(project);
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        if (this.projectId() !== id) {
          return;
        }

        this.loadError.set(this.messageFrom(error, 'project'));
        this.loading.set(false);
      },
    });
  }

  loadDocument(id: number): void {
    const requestId = ++this.documentRequestId;
    this.document.set(null);
    this.documentLoading.set(true);
    this.documentError.set(null);
    this.clearChanges();

    this.documentService
      .getByProjectId(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (document) => {
          if (requestId !== this.documentRequestId) {
            return;
          }

          this.document.set(document);
          this.documentLoading.set(false);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.documentRequestId) {
            return;
          }

          this.document.set(null);
          this.documentLoading.set(false);
          if (error.status !== 404) {
            this.documentError.set(this.messageFrom(error, 'specification'));
          }
        },
      });
  }

  building(): boolean {
    const status = this.generation();
    return status !== null && !status.finished;
  }

  buildStatus(): string {
    const status = this.generation();
    const latest = status?.events.at(-1)?.message;
    if (latest) {
      return latest;
    }

    return 'Building the project…';
  }

  selectedConversation(): AgentConversation | null {
    const selected = this.selectedConversationId();
    return this.conversations().find((conversation) => conversation.id === selected) ?? null;
  }

  selectConversation(id: number): void {
    this.followBuild = false;
    this.selectedConversationId.set(id);
    this.scrollThread();
  }

  private watchGeneration(id: number): void {
    this.generationSub?.unsubscribe();
    this.generationSub = timer(0, 1000)
      .pipe(
        switchMap(() =>
          this.projectsService.generationStatus(id).pipe(
            map((status) => ({ status, missing: false, failed: false })),
            catchError((error: HttpErrorResponse) =>
              of({ status: null, missing: error.status === 404, failed: error.status !== 404 }),
            ),
          ),
        ),
        takeWhile((result) => !result.missing && !result.failed && result.status !== null && !result.status.finished, true),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (this.projectId() !== id) {
          return;
        }

        if (result.missing || (result.status === null && !result.failed)) {
          this.generation.set(null);
          return;
        }

        if (result.failed || result.status === null) {
          this.generation.set({
            step: 'complete',
            phase: 'complete',
            finished: true,
            errors: ['The build progress could not be loaded.'],
            events: this.generation()?.events ?? [],
          });
          return;
        }

        this.generation.set(result.status);
        this.applySavedSteps(id, result.status.events ?? []);
        if (!result.status.finished && this.followBuild) {
          this.activeTab.set('conversations');
        }
        this.loadConversations(id, !result.status.finished && this.followBuild);
      });
  }

  private applySavedSteps(id: number, events: GenerationEvent[]): void {
    const counts = new Map<string, number>();
    for (const event of events) {
      if (event.phase === 'saved') {
        counts.set(event.step, (counts.get(event.step) ?? 0) + 1);
      }
    }

    const increased = (step: string) => (counts.get(step) ?? 0) > (this.savedCounts.get(step) ?? 0);
    if (increased('specification')) {
      this.loadDocument(id);
      this.loadQuestions(id);
    }
    if (increased('open-questions')) {
      this.loadQuestions(id);
    }
    if (increased('user-stories')) {
      this.storyRefresh.update((value) => value + 1);
      this.taskRefresh.update((value) => value + 1);
    }
    if (increased('tasks')) {
      this.taskRefresh.update((value) => value + 1);
    }
    if (increased('risks')) {
      this.riskRefresh.update((value) => value + 1);
    }
    if (increased('decisions')) {
      this.decisionRefresh.update((value) => value + 1);
    }

    this.savedCounts = counts;
  }

  selectTab(tab: ProjectTab): void {
    if (this.activeTab() === tab) {
      return;
    }

    this.followBuild = false;
    this.activeTab.set(tab);
    if (tab === 'discussion' || tab === 'conversations') {
      this.scrollThread();
    }
  }

  onTabKeydown(event: KeyboardEvent): void {
    const current = this.tabs.findIndex((tab) => tab.id === this.activeTab());
    if (current < 0) {
      return;
    }

    let next = current;
    if (event.key === 'ArrowRight') {
      next = (current + 1) % this.tabs.length;
    } else if (event.key === 'ArrowLeft') {
      next = (current - 1 + this.tabs.length) % this.tabs.length;
    } else if (event.key === 'Home') {
      next = 0;
    } else if (event.key === 'End') {
      next = this.tabs.length - 1;
    } else {
      return;
    }

    event.preventDefault();
    this.selectTab(this.tabs[next].id);
    queueMicrotask(() => document.getElementById(`tab-${this.tabs[next].id}`)?.focus());
  }

  activeTabLabel(): string {
    return this.tabs.find((tab) => tab.id === this.activeTab())?.label ?? '';
  }

  showQuestionsPanel(): boolean {
    return this.openQuestions().length > 0 || this.questionsError() !== null;
  }

  hasDocumentContent(): boolean {
    const document = this.document();
    return document !== null && documentMarkdown(document).length > 0;
  }

  showGenerateDocument(): boolean {
    return this.document() === null && !this.documentLoading() && !this.documentError();
  }

  openQuestions(): ListedQuestion[] {
    const waiting = this.waitingForUser() ? this.activeQuestion() : null;
    return this.questionItems()
      .filter((question) => question.status !== 'resolved')
      .map((question) => ({
        id: question.id,
        text: question.question,
        status: question.status,
        indicator:
          question.status === 'needs_input' || (waiting !== null && questionsMatch(question.question, waiting))
            ? 'needs input'
            : question.status === 'discussed'
              ? 'discussed'
              : 'new',
      }));
  }

  nextQuestionText(): string | null {
    const questions = this.openQuestions();
    if (questions.length === 0) {
      return null;
    }

    const anchor = this.waitingForUser() ? this.activeQuestion() : this.lastQuestion();
    if (!anchor) {
      return questions[0].text;
    }

    const index = questions.findIndex((question) => questionsMatch(question.text, anchor));
    if (this.waitingForUser()) {
      if (!questions.some((question) => !questionsMatch(question.text, anchor))) {
        return null;
      }

      const start = index < 0 ? 0 : index + 1;
      for (let offset = 0; offset < questions.length; offset += 1) {
        const candidate = questions[(start + offset) % questions.length];
        if (!questionsMatch(candidate.text, anchor)) {
          return candidate.text;
        }
      }

      return null;
    }

    if (index < 0) {
      return questions[0].text;
    }

    return questions[(index + 1) % questions.length].text;
  }

  isWaitingOn(question: string): boolean {
    return this.waitingForUser() && questionsMatch(this.activeQuestion(), question);
  }

  specificationMarkdown(): string {
    const document = this.document();
    return document === null ? '' : documentMarkdown(document);
  }

  changesLabel(): string {
    if (this.changesLoading()) {
      return 'Loading changes…';
    }

    return this.showingChanges() ? 'Show Final' : 'Show Latest Changes';
  }

  changesLegend(): string {
    const author = this.latestChanges()?.changedBy?.trim();
    const who = author ? `Latest changes by ${author}. ` : 'Latest changes. ';
    return `${who}Added text is highlighted in green. Removed text is highlighted in red.`;
  }

  diffHtml(): string {
    const document = this.document();
    const latest = this.latestChanges();
    if (!document || !latest) {
      return '';
    }

    return renderDocumentDiff(document, latest);
  }

  toggleLatestChanges(): void {
    this.changesNote.set(null);
    if (this.showingChanges()) {
      this.showingChanges.set(false);
      return;
    }

    const latest = this.latestChanges();
    if (latest) {
      this.openChanges(latest);
      return;
    }

    const id = this.projectId();
    if (id === null || this.changesLoading()) {
      return;
    }

    const requestId = ++this.changesRequestId;
    this.changesLoading.set(true);
    this.documentService
      .getLatestChanges(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (changes) => {
          if (requestId !== this.changesRequestId || this.projectId() !== id) {
            return;
          }

          this.latestChanges.set(changes);
          this.changesLoading.set(false);
          this.openChanges(changes);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.changesRequestId || this.projectId() !== id) {
            return;
          }

          this.changesLoading.set(false);
          this.changesNote.set(this.messageFrom(error, 'specification'));
        },
      });
  }

  onDraftInput(event: Event): void {
    this.draft.set((event.target as HTMLInputElement).value);
  }

  sendMessage(event: Event): void {
    event.preventDefault();

    const content = this.draft().trim();
    const id = this.projectId();
    if (!content || id === null || this.sending()) {
      return;
    }

    this.appendMessage({
      author: 'You',
      role: 'Owner',
      content,
      own: true,
    });
    this.draft.set('');
    this.sendError.set(null);
    this.sending.set(true);
    this.scrollThread();
    const action = ++this.actionId;

    if (this.waitingForUser()) {
      this.pendingLabel.set('Agents are continuing the discussion…');
      this.documentService
        .replyToDiscussion(id, content)
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (discussion) => {
            if (!this.isCurrent(action, id)) {
              return;
            }

            this.applyDiscussion(discussion);
          },
          error: (error: HttpErrorResponse) => {
            if (!this.isCurrent(action, id)) {
              return;
            }

            if (error.status === 409) {
              this.waitingForUser.set(false);
            }

            this.sendError.set(this.messageFrom(error, 'specification'));
            this.sending.set(false);
          },
        });
      return;
    }

    this.pendingLabel.set('Agent is responding…');
    this.projectsService
      .discuss(id, content)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          if (!this.isCurrent(action, id)) {
            return;
          }

          this.messages.update((messages) => [
            ...messages,
            {
              id: this.nextMessageId++,
              author: response.agent,
              role: response.role,
              content: response.message,
              own: false,
            },
          ]);
          this.sending.set(false);
          this.scrollThread();
        },
        error: (error: HttpErrorResponse) => {
          if (!this.isCurrent(action, id)) {
            return;
          }

          this.sendError.set(this.messageFrom(error, 'project'));
          this.sending.set(false);
        },
      });
  }

  generateDocument(): void {
    const id = this.projectId();
    if (id === null || this.sending() || !this.showGenerateDocument()) {
      return;
    }

    this.sendError.set(null);
    this.pendingLabel.set('Writing the initial specification…');
    this.sending.set(true);
    const action = ++this.actionId;

    this.documentService
      .generate(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (document) => {
          if (!this.isCurrent(action, id)) {
            return;
          }

          this.applyDocument(document);
          this.loadQuestions(id);
          this.appendMessage({
            author: 'Specification Agent',
            role: 'Product Manager',
            content: 'I created the initial specification.',
            own: false,
          });
          this.sending.set(false);
          this.scrollThread();
        },
        error: (error: HttpErrorResponse) => {
          if (!this.isCurrent(action, id)) {
            return;
          }

          this.sendError.set(this.messageFrom(error, 'specification'));
          this.sending.set(false);
        },
      });
  }

  discussNextQuestion(): void {
    const question = this.nextQuestionText();
    if (question) {
      this.discussQuestion(question);
    }
  }

  discussQuestion(question: string): void {
    const id = this.projectId();
    if (id === null || this.sending() || this.isWaitingOn(question) || !question.trim()) {
      return;
    }

    this.sendError.set(null);
    this.pendingLabel.set('Agents are discussing the open question…');
    this.sending.set(true);
    this.scrollThread();
    const action = ++this.actionId;

    this.documentService
      .discussOpenQuestion(id, question)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (discussion) => {
          if (!this.isCurrent(action, id)) {
            return;
          }

          this.applyDiscussion(discussion);
        },
        error: (error: HttpErrorResponse) => {
          if (!this.isCurrent(action, id)) {
            return;
          }

          this.sendError.set(this.messageFrom(error, 'specification'));
          this.sending.set(false);
        },
      });
  }

  initials(name: string): string {
    return name
      .split(' ')
      .filter((part) => part.length > 0)
      .slice(0, 2)
      .map((part) => part[0]?.toUpperCase() ?? '')
      .join('');
  }

  private isCurrent(action: number, projectId: number): boolean {
    return action === this.actionId && this.projectId() === projectId;
  }

  private welcomeMessage(): ChatMessage {
    return {
      id: 1,
      author: 'Facilitator',
      role: 'Discussion lead',
      content:
        'Choose an open question to discuss, or send a message to the product agent.',
      own: false,
    };
  }

  private resetConversation(): void {
    this.nextMessageId = 2;
    this.messages.set([this.welcomeMessage()]);
    this.draft.set('');
    this.sendError.set(null);
    this.sending.set(false);
    this.waitingForUser.set(false);
    this.activeQuestion.set(null);
    this.lastQuestion.set(null);
  }

  private loadDiscussion(id: number, action: number): void {
    this.documentService
      .getDiscussionSession(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (session) => {
          if (!this.isCurrent(action, id) || !session.waitingForUser) {
            return;
          }

          this.waitingForUser.set(true);
          this.activeQuestion.set(session.question);
          this.lastQuestion.set(session.question);
          for (const message of session.messages) {
            this.appendMessage(this.chatMessage(message));
          }
          this.scrollThread();
        },
        error: () => undefined,
      });
  }

  private applyDiscussion(discussion: OpenQuestionDiscussion): void {
    for (const message of discussion.messages) {
      this.appendMessage(this.chatMessage(message));
    }
    if (!discussion.waitingForUser && discussion.discussionCost != null) {
      this.appendMessage({
        author: 'Facilitator',
        role: 'Discussion lead',
        content: `This discussion cost ${formatUsd(discussion.discussionCost)}`,
        own: false,
      });
    }
    this.waitingForUser.set(discussion.waitingForUser);
    this.activeQuestion.set(discussion.waitingForUser ? discussion.question : null);
    this.lastQuestion.set(discussion.question);
    this.applyDocument(discussion.document);
    this.setQuestions(discussion.openQuestions ?? []);
    const id = this.projectId();
    if (id !== null) {
      this.loadConversations(id);
    }
    this.sending.set(false);
    this.scrollThread();
  }

  private chatMessage(message: DiscussResponse): Omit<ChatMessage, 'id'> {
    const own = message.agent === 'You';
    return {
      author: own ? 'You' : message.agent,
      role: message.role,
      content: message.message,
      own,
    };
  }

  private appendMessage(message: Omit<ChatMessage, 'id'>): void {
    this.messages.update((messages) => [
      ...messages,
      {
        id: this.nextMessageId++,
        ...message,
      },
    ]);
  }

  private loadConversations(id: number, followBuild = false): void {
    this.projectsService
      .conversations(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (conversations) => {
          if (this.projectId() !== id) {
            return;
          }

          const previousId = this.selectedConversationId();
          const previousCount =
            this.conversations().find((conversation) => conversation.id === previousId)?.messages.length ?? 0;
          this.conversations.set(conversations);
          this.conversationsError.set(null);
          const stillThere = conversations.some((conversation) => conversation.id === previousId);
          if (followBuild) {
            const build = conversations.find((conversation) => conversation.key === 'build');
            const next = build ?? conversations.at(-1) ?? null;
            this.selectedConversationId.set(next?.id ?? null);
            if (this.activeTab() === 'conversations' && (next?.messages.length ?? 0) !== previousCount) {
              this.scrollThread();
            }
            return;
          }

          if (!stillThere) {
            this.selectedConversationId.set(conversations.at(-1)?.id ?? conversations[0]?.id ?? null);
          }
        },
        error: (error: HttpErrorResponse) => {
          if (this.projectId() !== id) {
            return;
          }

          this.conversationsError.set(this.messageFrom(error, 'project'));
        },
      });
  }

  private loadQuestions(id: number): void {
    const requestId = ++this.questionsRequestId;
    this.questionsError.set(null);

    this.documentService
      .getOpenQuestions(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (questions) => {
          if (requestId !== this.questionsRequestId || this.projectId() !== id) {
            return;
          }

          this.questionItems.set(questions);
        },
        error: (error: HttpErrorResponse) => {
          if (requestId !== this.questionsRequestId || this.projectId() !== id) {
            return;
          }

          this.questionItems.set([]);
          if (error.status !== 404) {
            this.questionsError.set(this.messageFrom(error, 'specification'));
          }
        },
      });
  }

  private setQuestions(questions: ProjectOpenQuestion[]): void {
    this.questionsRequestId += 1;
    this.questionsError.set(null);
    this.questionItems.set(questions);
  }

  private applyDocument(document: SpecificationDocument): void {
    this.documentRequestId += 1;
    this.document.set(document);
    this.documentLoading.set(false);
    this.documentError.set(null);
    this.clearChanges();
  }

  private openChanges(latest: DocumentLatestChanges): void {
    const document = this.document();
    if (!document || !hasVisibleChanges(document, latest)) {
      this.showingChanges.set(false);
      this.changesNote.set('No earlier version to compare yet.');
      return;
    }

    this.showingChanges.set(true);
  }

  private clearChanges(): void {
    this.changesRequestId += 1;
    this.showingChanges.set(false);
    this.changesLoading.set(false);
    this.changesNote.set(null);
    this.latestChanges.set(null);
  }

  private scrollThread(): void {
    queueMicrotask(() => {
      requestAnimationFrame(() => {
        const element = this.thread?.nativeElement;
        if (element) {
          element.scrollTop = element.scrollHeight;
        }
      });
    });
  }

  private messageFrom(error: HttpErrorResponse, subject: 'project' | 'specification'): string {
    if (error.status === 0) {
      return 'Cannot reach the API. Start the backend at http://localhost:5080 and try again.';
    }

    if (error.status === 404) {
      return subject === 'project'
        ? 'This project was not found.'
        : 'This specification could not be loaded.';
    }

    const body = error.error as { title?: string; detail?: string } | null;
    if (error.status === 502 || error.status === 503) {
      return body?.detail || 'The agents service is unavailable. Start it at http://localhost:8000 and try again.';
    }

    return body?.detail || body?.title || 'Something went wrong. Please try again.';
  }
}
