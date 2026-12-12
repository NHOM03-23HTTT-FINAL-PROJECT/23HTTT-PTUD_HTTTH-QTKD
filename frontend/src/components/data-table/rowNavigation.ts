import type { MouseEvent } from 'react';

export function isRowClick(event: MouseEvent<HTMLElement>) {
  return !event.defaultPrevented && event.button === 0 && !event.metaKey && !event.ctrlKey && !event.shiftKey && !event.altKey
    && !(event.target instanceof Element && event.target.closest('a, button, input, select, textarea, summary, label, [role="button"]'))
    && window.getSelection()?.type !== 'Range';
}

export function openPrimaryRowLink(event: MouseEvent<HTMLElement>) {
  if (isRowClick(event)) event.currentTarget.querySelector<HTMLAnchorElement>('a[href]')?.click();
}
