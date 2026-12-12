import { render, screen } from '@testing-library/react';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';
import { InfoTag } from './InfoTag';
import { StatusPill } from './StatusPill';
import type { StatusKey } from './statusTokens';

// The approved mockup's "Durum etiketi — Tümü" tab and the token table in docs/design.md.
const EXPECTED: Array<[StatusKey, string, string]> = [
  ['DRAFT', 'TASLAK', 'slate'],
  ['SENT', 'GÖNDERİLDİ', 'sky'],
  ['REVISED_SENT', 'REVİZYONDA', 'amber'],
  ['WON', 'KAZANILDI', 'green'],
  ['LOST', 'KAYBEDİLDİ', 'red'],
  ['ABANDONED', 'VAZGEÇİLDİ', 'slate'],
  ['PENDING', 'BEKLİYOR', 'sky'],
  ['COLLECTED', 'TAHSİL EDİLDİ', 'green'],
  ['OVERDUE', 'GECİKTİ', 'red'],
  ['ACTIVE', 'AKTİF', 'sky'],
  ['COMPLETED', 'TAMAMLANDI', 'green'],
  ['CANCELLED', 'İPTAL', 'slate'],
];

describe('StatusPill and InfoTag', () => {
  it('AC2_each_domain_status_renders_its_text_and_tone', () => {
    render(
      <div>
        {EXPECTED.map(([status]) => (
          <StatusPill key={status} status={status} />
        ))}
      </div>,
    );
    expect(EXPECTED).toHaveLength(12);
    for (const [, text, tone] of EXPECTED) {
      const pill = screen.getByText(text);
      expect(pill).toHaveClass('pill', `p-${tone}`);
      expect(pill.textContent).toBe(text);
    }
  });

  it('AC2_info_tag_renders_dashed_neutral_text', () => {
    render(<InfoTag>süresi geçti</InfoTag>);
    const tag = screen.getByText('süresi geçti');
    expect(tag).toHaveClass('info-tag');
    expect(tag).not.toHaveClass('pill');

    const kitCss = readFileSync(resolve(import.meta.dirname, 'kit.css'), 'utf8');
    const rule = /\.info-tag\s*\{([^}]*)\}/.exec(kitCss)?.[1] ?? '';
    expect(rule).toMatch(/border:\s*1px dashed/);
    expect(rule).toMatch(/color:\s*var\(--slate\)/);
  });
});
