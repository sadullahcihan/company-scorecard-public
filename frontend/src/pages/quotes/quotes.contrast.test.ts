import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// WCAG 2.x relative luminance and contrast ratio (AC-11: WCAG AA, 4.5:1 for body text).
function luminance(hex: string): number {
  const channel = (i: number) => {
    const c = parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
}
function contrast(a: string, b: string): number {
  const hi = Math.max(luminance(a), luminance(b));
  const lo = Math.min(luminance(a), luminance(b));
  return (hi + 0.05) / (lo + 0.05);
}

// Vitest runs from frontend/; jsdom's import.meta.url is not a file URL.
const read = (path: string) => readFileSync(resolve(process.cwd(), path), 'utf8');

describe('quote page contrast', () => {
  it('AC11_muted_lines_on_the_selected_row_and_current_revision_meet_WCAG_AA', () => {
    const selectedBackground = read('src/styles.css').match(/--blue-soft:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    const muted =
      read('src/pages/quotes/quotes.css').match(
        /\.small\.q-meta,\s*\.rev \.small\s*\{[^}]*color:\s*(#[0-9a-fA-F]{6})/,
      )?.[1] ?? '';
    expect(selectedBackground).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(muted).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(contrast(muted, selectedBackground)).toBeGreaterThanOrEqual(4.5);
    expect(contrast(muted, '#ffffff')).toBeGreaterThanOrEqual(4.5);
  });
});
