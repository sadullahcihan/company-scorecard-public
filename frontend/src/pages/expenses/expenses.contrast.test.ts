import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// WCAG 2.x relative luminance and contrast ratio (AC-19: WCAG AA, 4.5:1 for body text).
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

describe('expenses page contrast', () => {
  it('AC19_muted_lines_on_the_selected_row_meet_WCAG_AA', () => {
    const selectedBackground = read('src/styles.css').match(/--blue-soft:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    const muted =
      read('src/pages/expenses/expenses.css').match(/\.small\.x-meta\s*\{[^}]*color:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    expect(selectedBackground).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(muted).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(contrast(muted, selectedBackground)).toBeGreaterThanOrEqual(4.5);
    expect(contrast(muted, '#ffffff')).toBeGreaterThanOrEqual(4.5);
  });

  it('L7_disabled_ghost_button_in_a_dialog_is_grey_not_primary_blue_and_keeps_AA_text', () => {
    const css = read('src/ui/kit.css');
    const rule = css.match(/\.btn\.btn-ghost\[disabled\]\s*\{([^}]*)\}/)?.[1] ?? '';
    const background = rule.match(/background:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    const color = rule.match(/color:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    expect(background).toBe('#f1f5f9');
    expect(contrast(color, background)).toBeGreaterThanOrEqual(4.5);
  });
});
