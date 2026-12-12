import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// Verify round 1 (V1-1, 3, 5, 6, 7, 8): jsdom does not load the stylesheet, so the mockup's measurements are pinned on the
// rules themselves (mockup 0015-karne-v2.html, `.mc`, `.kl`, `.bn`, `.ln`, `.scope`, `.row3 .soonc`).
const css = readFileSync(resolve(process.cwd(), 'src/pages/karne/karne.css'), 'utf8').replace(/\/\*[\s\S]*?\*\//g, '');

// The declarations of the rule whose selector is exactly `selector` (blocks are split at their closing brace).
function rule(selector: string): string {
  for (const block of css.split('}')) {
    const [prelude, body] = block.split('{');
    if (prelude?.trim() === selector) return body ?? '';
  }
  throw new Error(`rule ${selector} not found`);
}

describe('Karne v2 card styles follow the mockup', () => {
  it('V1_1_breakdown_label_is_muted_and_value_is_bold', () => {
    expect(rule('.v2c .v2kl span')).toMatch(/color:\s*var\(--mute\)/);
    expect(rule('.v2c .v2kl b')).toMatch(/font-weight:\s*700/);
  });

  it('V1_3_basis_line_is_12px_muted_with_a_top_divider_pinned_to_the_bottom', () => {
    const bn = rule('.v2c .v2bn');
    expect(bn).toMatch(/font-size:\s*12px/);
    expect(bn).toMatch(/color:\s*var\(--mute\)/);
    expect(bn).toMatch(/border-top:\s*1px solid var\(--line\)/);
    expect(bn).toMatch(/margin-top:\s*auto/);
  });

  it('V1_5_note_lines_have_weight_400', () => {
    expect(rule('.v2c .v2ln')).toMatch(/font-weight:\s*400/);
  });

  it('V1_6_card_padding_18_and_figure_margin_6', () => {
    expect(rule('.card.v2c')).toMatch(/padding:\s*18px 22px/);
    expect(rule('.v2c .fig')).toMatch(/margin:\s*6px 0/);
  });

  // Spec 0016 (R5) replaces V1_7_the_hedefe_card_does_not_stretch_and_the_row_keeps_three_columns: the Hedefe card left the row.
  it('V1_7_the_row_keeps_two_columns_and_has_no_soon_card', () => {
    expect(rule('.soonrow')).toMatch(/repeat\(2,\s*minmax\(0,\s*1fr\)\)/);
    expect(css).not.toMatch(/\.soonc/);
    expect(css).not.toMatch(/\.soonrow\.cols/);
  });

  it('S16_band_is_dark_full_width_with_a_capped_bar_and_one_column_on_a_phone', () => {
    expect(rule('.tband')).toMatch(/background:\s*var\(--rail\)/);
    expect(rule('.tband')).toMatch(/grid-template-columns:\s*minmax\(260px,\s*1\.1fr\) 2fr auto/);
    expect(rule('.tband .tbar')).toMatch(/overflow:\s*hidden/);
    expect(rule('.tband .tband-tag')).toMatch(/border:\s*1px dashed/);
    const phone = css.match(/@media \(max-width: 760px\)\s*\{([\s\S]*?)\n\}/)?.[1] ?? '';
    expect(phone).toMatch(/\.tband,\s*\.tband\.tband-none\s*\{[^}]*grid-template-columns:\s*minmax\(0,\s*1fr\)/);
  });

  it('V1_8_scope_tag_is_mixed_case_dashed_11px_600', () => {
    const scope = rule('.v2c .scope');
    expect(scope).toMatch(/text-transform:\s*none/);
    expect(scope).toMatch(/border:\s*1px dashed/);
    expect(scope).toMatch(/font-size:\s*11px/);
    expect(scope).toMatch(/font-weight:\s*600/);
  });

  it('CB15_phone_aging_row_stays_on_one_line', () => {
    const phone = css.match(/@media \(max-width: 760px\)\s*\{([\s\S]*?)\n\}/)?.[1] ?? '';
    const row = /\.age \.ar\s*\{([^}]*)\}/.exec(phone)?.[1] ?? '';
    // Label, bar and amount: three columns, so the amount never moves onto its own line.
    expect(row).toMatch(/grid-template-columns:\s*\d+px minmax\(0,\s*1fr\) auto/);
    expect(phone).toMatch(/\.age \.ar > span:last-child\s*\{[^}]*white-space:\s*nowrap/);
    expect(phone).not.toMatch(/grid-column:\s*1 \/ -1/);
  });

  it('CB15_chart_card_spacing_follows_mockup_0015', () => {
    expect(rule('.row2 .chart')).toMatch(/padding-bottom:\s*0/);
    expect(rule('.row2 .chart svg')).toMatch(/margin-top:\s*8px/);
    expect(rule('.row2 .chart .legend')).toMatch(/padding:\s*4px 22px/);
    expect(rule('.row2 .chart details')).toMatch(/padding:\s*0 22px 4px/);
  });
});
