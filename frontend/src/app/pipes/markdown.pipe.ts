import { Pipe, PipeTransform } from '@angular/core';
import { marked } from 'marked';

@Pipe({ name: 'markdown' })
export class MarkdownPipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    const content = value?.trim();
    if (!content) {
      return '';
    }

    return marked.parse(content, { async: false }) as string;
  }
}
