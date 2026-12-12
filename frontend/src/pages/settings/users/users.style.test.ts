import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

const usersCss = readFileSync(resolve(import.meta.dirname, 'users.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');

/** The declarations of every rule whose selector list contains `selector` exactly, merged in source order. */
function declarations(selector: string): Record<string, string> {
  const merged: Record<string, string> = {};
  for (const match of usersCss.matchAll(/([^{}]+)\{([^}]*)\}/g)) {
    const selectors = (match[1] ?? '').split(',').map((s) => s.trim());
    if (!selectors.includes(selector)) continue;
    for (const declaration of (match[2] ?? '').split(';')) {
      const [property, ...value] = declaration.split(':');
      if (property !== undefined && value.length > 0) merged[property.trim()] = value.join(':').trim();
    }
  }
  return merged;
}

// The pins hold the mockup's measures (company-scorecard.design/0012-users.html), which a component test cannot see.
describe('users.css against the 0012 mockup', () => {
  it('AC16_role_card_radio_is_small_and_inline_like_the_mockup', () => {
    expect(declarations('.usr-role input')).toMatchObject({
      flex: 'none',
      width: '18px',
      height: '18px',
      'min-height': '18px',
      padding: '0',
    });
  });

  it('AC16_role_card_text_column_takes_the_rest_of_the_card', () => {
    expect(declarations('.usr-role-text')).toMatchObject({ flex: '1', 'min-width': '0' });
    // Two classes deep: the kit's ".dlg label" (one class and one element) would otherwise set the card's margin.
    expect(declarations('.usr-roles .usr-role')).toMatchObject({
      display: 'flex',
      margin: '0',
      padding: '10px 12px',
      'font-weight': '400',
    });
    expect(declarations('.usr-role b')).toMatchObject({ 'font-size': '14px' });
    expect(declarations('.usr-role small')).toMatchObject({ 'font-size': '12px' });
  });
});

// Spec 0019 VERIFY V1-2 (phone): the tint is on the grid row, so no cell shows a block of its own behind the actions button.
describe('users.css phone row highlight', () => {
  it('V1_2_phone_tint_sits_on_the_row_and_cells_stay_transparent', () => {
    expect(usersCss).toMatch(
      /\.utab tbody tr\.usr-row-hl,\s*\.utab tbody tr\.usr-row-new\s*\{\s*background: var\(--blue-soft\);/,
    );
    expect(usersCss).toMatch(/\.usr-row-hl td,\s*\.usr-row-new td\s*\{\s*background: transparent;/);
  });
});

describe('kit.css phone reset dialog', () => {
  const kit = readFileSync(resolve(import.meta.dirname, '../../../ui/kit.css'), 'utf8').replace(
    /\/\*[\s\S]*?\*\//g,
    '',
  );
  it('V1_2_dlg_top_is_an_inset_card_with_all_corners_rounded', () => {
    const block = /\.dlg-top\s*\{([^}]*)\}/.exec(kit)?.[1] ?? '';
    expect(block).toMatch(/border-radius:\s*var\(--r, 12px\)\s*;/);
    expect(kit).toMatch(/\.overlay:has\(\.dlg-top\)\s*\{[^}]*padding:\s*70px 14px 14px/);
  });
});
