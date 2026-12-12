import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

const css = readFileSync(resolve(process.cwd(), 'src/pages/jobs/jobs.css'), 'utf8');

function luminance(hex: string): number {
  const [r, g, b] = [1, 3, 5]
    .map((i) => parseInt(hex.slice(i, i + 2), 16) / 255)
    .map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r! + 0.7152 * g! + 0.0722 * b!;
}

describe('jobs.css (spec 0018)', () => {
  it('CB12_plan_card_to_gecmis_gap_is_12px', () => {
    expect(css).toMatch(/\.jobs-heroes\s*~\s*\.card\s*\+\s*\.card\s*\{[^}]*margin-top:\s*12px/);
  });

  it('CB12_locked_amount_field_f1f5f9_334155', () => {
    const body = /\.plan-editor input\.locked\s*\{([^}]*)\}/.exec(css)?.[1] ?? '';
    expect(body).toMatch(/background:\s*#f1f5f9/);
    expect(body).toMatch(/color:\s*#334155/);
    const [light, dark] = [luminance('#f1f5f9'), luminance('#334155')];
    expect(((light + 0.05) / (dark + 0.05)).toFixed(2)).toBe('9.45');
  });
});
