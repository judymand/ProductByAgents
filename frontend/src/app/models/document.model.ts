export interface SpecificationDocument {
  id: number;
  projectId: number;
  overview: string | null;
  problemStatement: string | null;
  targetUsers: string | null;
  initialScope: string | null;
  userFlow: string | null;
  architecture: string | null;
  edgeCases: string | null;
  nonFunctional: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface DocumentSectionChange {
  section: string;
  oldValue: string | null;
  newValue: string | null;
}

export interface DocumentLatestChanges {
  documentId: number;
  changedAt: string | null;
  changedBy: string | null;
  sections: DocumentSectionChange[];
}

export const documentSections: ReadonlyArray<{
  title: string;
  key: keyof SpecificationDocument;
  name: string;
}> = [
  { title: 'Overview', key: 'overview', name: 'Overview' },
  { title: 'Problem Statement', key: 'problemStatement', name: 'ProblemStatement' },
  { title: 'Target Users', key: 'targetUsers', name: 'TargetUsers' },
  { title: 'Initial Scope', key: 'initialScope', name: 'InitialScope' },
  { title: 'User Flow', key: 'userFlow', name: 'UserFlow' },
  { title: 'Architecture', key: 'architecture', name: 'Architecture' },
  { title: 'Edge Cases', key: 'edgeCases', name: 'EdgeCases' },
  { title: 'Non-Functional', key: 'nonFunctional', name: 'NonFunctional' },
];

const bullet = /^(?:[-*+]|\d+[.)])\s+/;
const statusTag = /^\[(resolved|unresolved|blocked|discussed)\]\s*/i;

export type OpenQuestionStatus = 'new' | 'discussed' | 'needs_input' | 'resolved';

export interface ProjectOpenQuestion {
  id: number;
  projectId: number;
  question: string;
  status: OpenQuestionStatus;
  createdAt: string;
  updatedAt: string;
}

export function questionsMatch(left: string | null | undefined, right: string | null | undefined): boolean {
  const a = normalizeQuestion(left);
  const b = normalizeQuestion(right);
  if (!a || !b) {
    return false;
  }

  if (a === b) {
    return true;
  }

  return a.length >= 12 && b.length >= 12 && (a.includes(b) || b.includes(a));
}

function normalizeQuestion(value: string | null | undefined): string {
  return (value ?? '')
    .replace(bullet, '')
    .replace(statusTag, '')
    .replace(/\s+/g, ' ')
    .trim()
    .replace(/^[.?:;"'`*_~\s]+|[.?:;"'`*_~\s]+$/g, '')
    .toLowerCase();
}

export function displaySectionValue(
  _key: keyof SpecificationDocument,
  value: string | null | undefined,
): string {
  if (typeof value !== 'string' || value.trim().length === 0) {
    return '';
  }

  return value.trim();
}

export function documentMarkdown(document: SpecificationDocument): string {
  return documentSections
    .map(({ title, key }) => {
      const body = displaySectionValue(key, document[key] as string | null);
      return body.length > 0 ? `## ${title}\n\n${body}` : '';
    })
    .filter((section) => section.length > 0)
    .join('\n\n');
}
