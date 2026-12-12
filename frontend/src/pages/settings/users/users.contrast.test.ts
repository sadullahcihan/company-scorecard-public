import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

const styles = readFileSync(resolve(import.meta.dirname, '../../../styles.css'), 'utf8');
const usersCss = readFileSync(resolve(import.meta.dirname, 'users.css'), 'utf8');

function variable(name: string): string {
  const value = new RegExp(`--${name}:\\s*(#[0-9a-fA-F]{6})\\s*;`).exec(styles)?.[1];
  if (value === undefined) throw new Error(`--${name} missing in styles.css`);
  return value;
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

describe('users.css', () => {
  it('AC16_muted_deactivated_row_text_is_at_least_4_5_to_1_on_white', () => {
    const rule = /\.usr-row-off \.nm,\s*\.usr-row-off \.usr-email\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const colour = /color:\s*var\(--([\w-]+)\)/.exec(rule ?? '')?.[1];
    expect(colour).toBeDefined();
    expect(contrast(variable(colour!), '#ffffff')).toBeGreaterThanOrEqual(4.5);
  });

  it('AC16_selected_role_card_description_is_at_least_4_5_to_1_on_its_background', () => {
    const cardRule = /\.usr-role\.on\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const background = /background:\s*var\(--([\w-]+)\)/.exec(cardRule ?? '')?.[1];
    const textRule = /\.usr-role\.on small\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const colour = /color:\s*var\(--([\w-]+)\)/.exec(textRule ?? '')?.[1];
    expect(background).toBeDefined();
    expect(colour).toBeDefined();
    expect(contrast(variable(colour!), variable(background!))).toBeGreaterThanOrEqual(4.5);
  });

  it('AC16_current_role_marker_is_at_least_4_5_to_1_on_white_and_on_the_selected_card', () => {
    const plain = /\.usr-cur\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const selected = /\.usr-role\.on \.usr-cur\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const cardRule = /\.usr-role\.on\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const colourOf = (rule: string | undefined) => /color:\s*var\(--([\w-]+)\)/.exec(rule ?? '')?.[1];
    const background = /background:\s*var\(--([\w-]+)\)/.exec(cardRule ?? '')?.[1];
    expect(colourOf(plain)).toBeDefined();
    expect(colourOf(selected)).toBeDefined();
    expect(contrast(variable(colourOf(plain)!), '#ffffff')).toBeGreaterThanOrEqual(4.5);
    expect(contrast(variable(colourOf(selected)!), variable(background!))).toBeGreaterThanOrEqual(4.5);
  });

  it('AC16_unselected_role_card_description_is_at_least_4_5_to_1_on_white', () => {
    // The rule that sets the colour (".usr-role b, .usr-role small" only sets the display).
    const colour = [...usersCss.matchAll(/(?:^|\})\s*\.usr-role small\s*\{([^}]*)\}/g)]
      .map((m) => /color:\s*var\(--([\w-]+)\)/.exec(m[1] ?? '')?.[1])
      .find((found) => found !== undefined);
    expect(colour).toBeDefined();
    expect(contrast(variable(colour!), '#ffffff')).toBeGreaterThanOrEqual(4.5);
  });

  it('AC16_just_added_row_email_is_at_least_4_5_to_1_on_its_light_blue', () => {
    const rowRule = /\.usr-row-new td\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const background = /background:\s*var\(--([\w-]+)\)/.exec(rowRule ?? '')?.[1];
    const textRule = /\.usr-row-new \.usr-email\s*\{([^}]*)\}/.exec(usersCss)?.[1];
    const colour = /color:\s*var\(--([\w-]+)\)/.exec(textRule ?? '')?.[1];
    expect(background).toBe('blue-soft');
    expect(colour).toBeDefined();
    expect(contrast(variable(colour!), variable(background!))).toBeGreaterThanOrEqual(4.5);
  });

  it('AC16_pasif_pill_is_slate_on_slate_bg_at_least_4_5_to_1', () => {
    expect(contrast(variable('slate'), variable('slate-bg'))).toBeGreaterThanOrEqual(4.5);
  });

  it('AC16_every_class_in_users_css_is_usr_prefixed_or_scoped_under_one', () => {
    const bare = usersCss.replace(/\/\*[\s\S]*?\*\//g, '');
    const selectors = [...bare.matchAll(/([^{}]+)\{/g)]
      .map((m) => (m[1] ?? '').trim())
      .filter((prelude) => !prelude.startsWith('@'))
      .flatMap((prelude) => prelude.split(',').map((s) => s.trim()));
    expect(selectors.filter((selector) => !/^\.(usr-|utab)/.test(selector))).toEqual([]);
  });
});
