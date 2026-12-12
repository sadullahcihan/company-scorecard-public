import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// WCAG 2.x relative luminance and contrast ratio (AC-10: WCAG AA, 4.5:1 for body text).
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

// Vitest runs from frontend/ (npm --prefix frontend); jsdom's import.meta.url is not a file URL.
const css = readFileSync(resolve(process.cwd(), 'src/styles.css'), 'utf8');
function ruleColor(selector: string): string {
  const block = css.match(new RegExp(`(^|\\n)${selector.replace('.', '\\.')}\\s*\\{([^}]*)\\}`))?.[2] ?? '';
  const value = block.match(/(?:^|;|\s)color:\s*([^;]+);/)?.[1]?.trim() ?? '';
  const variable = value.match(/^var\((--[\w-]+)\)$/)?.[1];
  const resolved = variable ? (css.match(new RegExp(`${variable}:\\s*(#[0-9a-fA-F]{6})`))?.[1] ?? '') : value;
  return resolved;
}

describe('styles contrast', () => {
  it('AC10_page_subtitle_meets_WCAG_AA_on_the_canvas', () => {
    const canvas = css.match(/--bg:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    const subtitle = ruleColor('.psub');
    expect(canvas).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(subtitle).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(contrast(subtitle, canvas)).toBeGreaterThanOrEqual(4.5);
  });

  it('PB5_rail_wordmark_karnesi_stays_60a5fa', () => {
    const wordmark = css.match(/(?:^|\n)\.brand b\s*\{([^}]*)\}/)?.[1] ?? '';
    expect(wordmark).toMatch(/color:\s*#60a5fa\s*;/);
    const brand = css.match(/(?:^|\n)\.brand\s*\{([^}]*)\}/)?.[1] ?? '';
    expect(brand).toMatch(/font-weight:\s*800\s*;/);
  });

  it('V1_1_top_bar_name_in_the_current_page_state_meets_AA_on_the_tint', () => {
    const tint = css.match(/--blue-soft:\s*(#[0-9a-fA-F]{6})/)?.[1] ?? '';
    const name = ruleColor('.top .me.on .nm');
    expect(tint).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(name).toMatch(/^#[0-9a-fA-F]{6}$/);
    expect(contrast(name, tint)).toBeGreaterThanOrEqual(4.5);
  });
});
