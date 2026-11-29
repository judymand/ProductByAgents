import { marked } from 'marked';

import { displaySectionValue, documentSections } from './document.model';
import type { DocumentLatestChanges, SpecificationDocument } from './document.model';

type DiffType = 'equal' | 'insert' | 'delete';

interface Piece {
  type: DiffType;
  text: string;
}

const headingPattern = /^(#{1,6})[ \t]+/;
const listPattern = /^([-*+]|\d+[.)])[ \t]+/;

export function hasVisibleChanges(document: SpecificationDocument, latest: DocumentLatestChanges): boolean {
  return documentSections.some(({ key, name }) => {
    const change = latest.sections.find((section) => section.section === name);
    if (!change) {
      return false;
    }

    const previous = displaySectionValue(key, change.oldValue);
    const current = displaySectionValue(key, document[key] as string | null);
    return diffPieces(previous, current).some((piece) => piece.type !== 'equal');
  });
}

export function renderDocumentDiff(document: SpecificationDocument, latest: DocumentLatestChanges): string {
  return documentSections
    .map(({ title, key, name }) => {
      const current = displaySectionValue(key, document[key] as string | null);
      const change = latest.sections.find((section) => section.section === name);
      const previous = change ? displaySectionValue(key, change.oldValue) : current;
      if (!previous && !current) {
        return '';
      }

      if (!change || previous === current) {
        return markdownSection(title, current);
      }

      const pieces = diffPieces(previous, current);
      if (!pieces.some((piece) => piece.type !== 'equal')) {
        return markdownSection(title, current);
      }

      return `<h2>${escapeHtml(title)}</h2>${renderBlocks(splitLines(pieces))}`;
    })
    .filter((section) => section.length > 0)
    .join('');
}

function markdownSection(title: string, body: string): string {
  if (!body) {
    return '';
  }

  return marked.parse(`## ${title}\n\n${body}`, { async: false }) as string;
}

function diffPieces(previous: string, next: string): Piece[] {
  if (previous === next) {
    return [{ type: 'equal', text: next }];
  }

  const ops = diffSequence(previous.split('\n'), next.split('\n'));
  const pieces: Piece[] = [];
  let index = 0;

  while (index < ops.length) {
    if (ops[index].type === 'equal') {
      pushBreak(pieces);
      pieces.push({ type: 'equal', text: ops[index].value });
      index += 1;
      continue;
    }

    const removed: string[] = [];
    const added: string[] = [];
    while (index < ops.length && ops[index].type !== 'equal') {
      if (ops[index].type === 'delete') {
        removed.push(ops[index].value);
      } else {
        added.push(ops[index].value);
      }
      index += 1;
    }

    pushBreak(pieces);
    pieces.push(...diffWords(removed.join('\n'), added.join('\n')));
  }

  return soften(mergePieces(pieces));
}

function pushBreak(pieces: Piece[]): void {
  if (pieces.length > 0) {
    pieces.push({ type: 'equal', text: '\n' });
  }
}

function diffWords(previous: string, next: string): Piece[] {
  const before = tokenize(previous);
  const after = tokenize(next);
  if (before.length * after.length > 1_000_000) {
    const pieces: Piece[] = [];
    if (previous) {
      pieces.push({ type: 'delete', text: previous });
    }
    if (previous && next) {
      pieces.push({ type: 'equal', text: '\n' });
    }
    if (next) {
      pieces.push({ type: 'insert', text: next });
    }
    return pieces;
  }

  return diffSequence(before, after).map((op) => ({ type: op.type, text: op.value }));
}

function tokenize(text: string): string[] {
  if (!text) {
    return [];
  }

  return text.split(/(\s+)/).filter((part) => part.length > 0);
}

function soften(pieces: Piece[]): Piece[] {
  return mergePieces(
    pieces.map((piece) =>
      piece.type !== 'equal' && /^\s+$/.test(piece.text) ? { type: 'equal', text: piece.text } : piece,
    ),
  );
}

function mergePieces(pieces: Piece[]): Piece[] {
  const merged: Piece[] = [];
  for (const piece of pieces) {
    const last = merged[merged.length - 1];
    if (last && last.type === piece.type) {
      last.text += piece.text;
    } else if (piece.text.length > 0) {
      merged.push({ type: piece.type, text: piece.text });
    }
  }
  return merged;
}

function diffSequence<T extends string>(
  before: T[],
  after: T[],
): Array<{ type: DiffType; value: T }> {
  const rows = before.length;
  const columns = after.length;
  if (rows === 0) {
    return after.map((value) => ({ type: 'insert', value }));
  }
  if (columns === 0) {
    return before.map((value) => ({ type: 'delete', value }));
  }

  const width = columns + 1;
  const scores = new Uint32Array((rows + 1) * width);
  const indexAt = (row: number, column: number) => row * width + column;

  for (let row = rows - 1; row >= 0; row -= 1) {
    for (let column = columns - 1; column >= 0; column -= 1) {
      scores[indexAt(row, column)] =
        before[row] === after[column]
          ? scores[indexAt(row + 1, column + 1)] + 1
          : Math.max(scores[indexAt(row + 1, column)], scores[indexAt(row, column + 1)]);
    }
  }

  const ops: Array<{ type: DiffType; value: T }> = [];
  let row = 0;
  let column = 0;
  while (row < rows && column < columns) {
    if (before[row] === after[column]) {
      ops.push({ type: 'equal', value: before[row] });
      row += 1;
      column += 1;
    } else if (scores[indexAt(row + 1, column)] >= scores[indexAt(row, column + 1)]) {
      ops.push({ type: 'delete', value: before[row] });
      row += 1;
    } else {
      ops.push({ type: 'insert', value: after[column] });
      column += 1;
    }
  }

  while (row < rows) {
    ops.push({ type: 'delete', value: before[row] });
    row += 1;
  }
  while (column < columns) {
    ops.push({ type: 'insert', value: after[column] });
    column += 1;
  }

  return ops;
}

function splitLines(pieces: Piece[]): Piece[][] {
  const lines: Piece[][] = [[]];
  for (const piece of pieces) {
    const parts = piece.text.split('\n');
    parts.forEach((part, index) => {
      if (index > 0) {
        lines.push([]);
      }
      if (part.length > 0) {
        lines[lines.length - 1].push({ type: piece.type, text: part });
      }
    });
  }
  return lines;
}

function renderBlocks(lines: Piece[][]): string {
  let html = '';
  let index = 0;

  while (index < lines.length) {
    if (isBlank(lines[index])) {
      index += 1;
      continue;
    }

    const raw = lineText(lines[index]);
    const heading = raw.match(headingPattern);
    if (heading) {
      const level = heading[1].length;
      html += `<h${level}>${renderContent(skipChars(lines[index], heading[0].length))}</h${level}>`;
      index += 1;
      continue;
    }

    const marker = raw.match(listPattern);
    if (marker) {
      const ordered = /^\d/.test(marker[1]);
      const tag = ordered ? 'ol' : 'ul';
      const items: string[] = [];
      while (index < lines.length && !isBlank(lines[index])) {
        const item = lineText(lines[index]).match(listPattern);
        if (!item || /^\d/.test(item[1]) !== ordered) {
          break;
        }
        items.push(`<li>${renderContent(skipChars(lines[index], item[0].length))}</li>`);
        index += 1;
      }
      html += `<${tag}>${items.join('')}</${tag}>`;
      continue;
    }

    const paragraph: Piece[][] = [];
    while (index < lines.length && !isBlank(lines[index])) {
      const text = lineText(lines[index]);
      if (headingPattern.test(text) || listPattern.test(text)) {
        break;
      }
      paragraph.push(lines[index]);
      index += 1;
    }
    html += `<p>${renderContent(joinParagraph(paragraph))}</p>`;
  }

  return html;
}

function joinParagraph(lines: Piece[][]): Piece[] {
  const joined: Piece[] = [];
  lines.forEach((line, lineIndex) => {
    if (lineIndex > 0) {
      joined.push({ type: 'equal', text: ' ' });
    }
    joined.push(...line);
  });
  return joined;
}

function renderContent(pieces: Piece[]): string {
  return mergePieces(pieces)
    .map((piece) => {
      if (piece.type === 'equal') {
        return formatInline(piece.text);
      }

      const css = piece.type === 'insert' ? 'diff-add' : 'diff-del';
      return `<span class="${css}">${escapeHtml(stripMarkers(piece.text))}</span>`;
    })
    .join('');
}

function skipChars(pieces: Piece[], count: number): Piece[] {
  const result: Piece[] = [];
  let remaining = count;
  for (const piece of pieces) {
    if (remaining <= 0) {
      result.push(piece);
      continue;
    }
    if (piece.text.length <= remaining) {
      remaining -= piece.text.length;
      continue;
    }
    result.push({ type: piece.type, text: piece.text.slice(remaining) });
    remaining = 0;
  }
  return result;
}

function isBlank(line: Piece[]): boolean {
  return lineText(line).trim().length === 0;
}

function lineText(line: Piece[]): string {
  return line.map((piece) => piece.text).join('');
}

function formatInline(value: string): string {
  return escapeHtml(value)
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
    .replace(/(^|[\s(])\*([^*\n]+)\*/g, '$1<em>$2</em>');
}

function stripMarkers(value: string): string {
  return value.replace(/\*\*/g, '').replace(/`/g, '');
}

function escapeHtml(value: string): string {
  return value
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;');
}
