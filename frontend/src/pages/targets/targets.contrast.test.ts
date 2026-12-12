import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// WCAG 2.x relative luminance and contrast ratio (spec 0016 AC-15: WCAG AA, 4.5:1 for body text).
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

// Vitest runs from frontend/ (npm --prefix frontend).
const styles = readFileSync(resolve(process.cwd(), 'src/styles.css'), 'utf8');
const targetsCss = readFileSync(resolve(process.cwd(), 'src/pages/targets/targets.css'), 'utf8');
const page = readFileSync(resolve(process.cwd(), 'src/pages/TargetsPage.tsx'), 'utf8');

describe('targets contrast', () => {
  it('V1_2_read_only_line_is_at_least_4_5_to_1_on_the_page_background', () => {
    expect(page).toMatch(/<span className="small t-readonly">\{READ_ONLY_LINE\}<\/span>/);
    const canvas = styles.match(/--bg:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    const colour = targetsCss.match(/(?:^|\n)\.small\.t-readonly\s*\{[^}]*?color:\s*(#[0-9a-fA-F]{6})\s*;/)?.[1] ?? '';
    expect(canvas).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(colour).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(contrast(colour, canvas)).toBeGreaterThanOrEqual(4.5);
  });
});
