import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';
import { STATUS_TOKENS } from './statusTokens';

const styles = readFileSync(resolve(import.meta.dirname, '../styles.css'), 'utf8');
const kit = readFileSync(resolve(import.meta.dirname, 'kit.css'), 'utf8');
const css = `${styles}\n${kit}`;

function variable(name: string): string {
  const value = new RegExp(`--${name}:\\s*(#[0-9a-fA-F]{6})\\s*;`).exec(styles)?.[1];
  if (value === undefined) throw new Error(`--${name} missing in styles.css`);
  return value;
}

function resolveColour(value: string | undefined): string {
  const v = (value ?? '').trim();
  const ref = /^var\(--([\w-]+)\)$/.exec(v);
  if (ref) return variable(ref[1]!);
  if (/^#[0-9a-fA-F]{6}$/.test(v)) return v;
  throw new Error(`unsupported colour "${v}"`);
}

/** The declarations of the first rule whose selector is exactly `selector` (at a line start). */
function declarations(selector: string): Record<string, string> {
  const escaped = selector.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  const match = new RegExp(`(?:^|\\n)${escaped}\\s*\\{([^}]*)\\}`).exec(css);
  if (!match) throw new Error(`rule ${selector} missing`);
  return Object.fromEntries(
    match[1]!
      .replace(/\/\*[\s\S]*?\*\//g, '')
      .split(';')
      .map((line) => line.trim())
      .filter((line) => line.includes(':'))
      .map((line) => [line.slice(0, line.indexOf(':')).trim(), line.slice(line.indexOf(':') + 1).trim()]),
  );
}

function luminance(hex: string): number {
  const [r, g, b] = [1, 3, 5]
    .map((i) => parseInt(hex.slice(i, i + 2), 16) / 255)
    .map((c) => (c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r! + 0.7152 * g! + 0.0722 * b!;
}

function contrast(foreground: string, background: string): number {
  const [light, dark] = [luminance(foreground), luminance(background)].sort((a, b) => b - a);
  return (light! + 0.05) / (dark! + 0.05);
}

describe('colour contrast (WCAG AA)', () => {
  it('AC2_every_pill_colour_pair_has_contrast_at_least_4_5', () => {
    const tones = [...new Set(Object.values(STATUS_TOKENS).map((token) => token.tone))].sort();
    expect(tones).toEqual(['amber', 'green', 'red', 'sky', 'slate']);

    const pairs: Array<[string, string, string]> = tones.map((tone) => {
      const rule = declarations(`.p-${tone}`);
      return [`.p-${tone}`, resolveColour(rule.color), resolveColour(rule.background)];
    });
    pairs.push(['.info-tag on card', resolveColour(declarations('.info-tag').color), variable('card')]);
    pairs.push(['.dark .subn on rail', resolveColour(declarations('.dark .subn').color), variable('rail')]);
    pairs.push(['.dark .lbl on rail', resolveColour(declarations('.dark .lbl').color), variable('rail')]);

    expect(pairs).toHaveLength(8);
    for (const [name, foreground, background] of pairs) {
      expect({ name, atLeast4_5: contrast(foreground, background) >= 4.5 }).toEqual({ name, atLeast4_5: true });
    }
  });
});

describe('disabled ghost button contrast (CB-1)', () => {
  it('CB1_disabled_ghost_text_has_at_least_4_5_contrast_on_its_fill', () => {
    const rule = declarations('.btn.btn-ghost[disabled]');
    const ratio = contrast(resolveColour(rule.color), resolveColour(rule.background));
    expect(ratio).toBeGreaterThanOrEqual(4.5);
    expect(ratio.toFixed(2)).toBe('6.92');
  });
});

describe('disabled primary button contrast (spec 0018, CB-4)', () => {
  it('CB4_disabled_text_475569_on_e2e8f0_is_6_15', () => {
    const rule = declarations('.btn[disabled]');
    const ratio = contrast(resolveColour(rule.color), resolveColour(rule.background));
    expect(rule.color).toBe('#475569');
    expect(rule.background).toBe('#e2e8f0');
    expect(ratio.toFixed(2)).toBe('6.15');
  });
});
