import { render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { FINANCE_ME, OWNER_ME, json, mockFetch, renderApp } from '../../test/helpers';
import { TARGETS_2026, TARGETS_2027, TARGETS_CURRENT_URL, targetYear } from '../../test/targetsFixtures';
import { TargetFigures } from './TargetFigures';
import { TargetTable } from './TargetTable';

const rowOf = (name: string | RegExp) => screen.getByRole('row', { name });
const cells = (row: HTMLElement) =>
  within(row)
    .getAllByRole('cell')
    .map((cell) => cell.textContent);

describe('TargetTable (spec 0016)', () => {
  it('AC1_rows_quarters_year_and_three_figures', () => {
    render(
      <>
        <TargetFigures data={TARGETS_2026} />
        <TargetTable data={TARGETS_2026} />
      </>,
    );

    expect(screen.getByRole('table', { name: '2026 aylık hedef ve tahsil edilen' })).toBeInTheDocument();
    expect(cells(rowOf(/^Ocak/))).toEqual(['Ocak', '₺180.000', '₺150.000', '−₺30.000', '%83', '₺120.000']);
    expect(cells(rowOf(/^Mart/))).toEqual(['Mart', '₺200.000', '₺210.000', '+₺10.000', '%105', '₺160.000']);
    expect(cells(rowOf(/^Kasım/))).toEqual(['Kasım', '₺280.000', '₺400.000,50', '+₺120.000,50', '%143', '₺230.000']);
    expect(cells(rowOf(/^Aralık/))).toEqual([
      'Aralık devam ediyor',
      '₺320.000',
      '₺30.000',
      '−₺290.000',
      '%9',
      '₺260.000',
    ]);
    expect(cells(rowOf(/^4\. çeyrek/))).toEqual([
      '4. çeyrek',
      '₺900.000',
      '₺680.000,50',
      '−₺219.999,50',
      '%76',
      '₺700.000',
    ]);
    expect(cells(rowOf(/^Yıl toplamı/))).toEqual([
      'Yıl toplamı',
      '₺2.670.000',
      '₺2.410.000,50',
      '−₺259.999,50',
      '%90',
      '₺2.040.000',
    ]);
    expect(screen.getAllByRole('row')).toHaveLength(1 + 12 + 4 + 1);

    expect(screen.getByText('2026 hedefi').parentElement).toHaveTextContent('₺2,67M12 ayın toplamı');
    expect(screen.getByText('Tahsil edilen', { selector: '.lbl' }).parentElement).toHaveTextContent(
      '₺2,41M%90 gerçekleşme · Aralık devam ediyor',
    );
    expect(screen.getByText('Geçen yıl (2025) tahsil edilen').parentElement).toHaveTextContent('₺2,04M');
  });

  it('AC3_dashes_negative_in_ink_2027_empty_owner_only', async () => {
    const targets = [...TARGETS_2026.months.map((m) => m.target)];
    targets[1] = null; // Şubat: no target
    targets[6] = 0;
    targets[7] = 0;
    targets[8] = 0; // 3. çeyrek: ₺0 in sum
    const collected = TARGETS_2026.months.map((m, i) => (i >= 10 ? null : m.collected)); // Kasım and Aralık not begun
    render(<TargetTable data={targetYear({ targets, collected, running: 10 })} />);

    expect(cells(rowOf(/^Şubat/))).toEqual(['Şubat', 'hedef yok', '₺170.000', '—', '—', '₺140.000']);
    expect(cells(rowOf(/^Kasım/))).toEqual(['Kasım', '₺280.000', '—', '—', '—', '₺230.000']);
    expect(cells(rowOf(/^3\. çeyrek/))[4]).toBe('—');
    // 1. çeyrek sums the two months that have a target.
    expect(cells(rowOf(/^1\. çeyrek/))[1]).toBe('₺380.000');
    const negative = within(rowOf(/^Ocak/)).getAllByRole('cell')[3]!;
    expect(negative).toHaveTextContent('−₺30.000');
    expect(within(negative).getByLabelText('eksi')).toBeInTheDocument();
    expect(negative.className).not.toMatch(/red/);
    expect(negative.querySelector('.red')).toBeNull();
  });

  it.each([
    ['Owner', OWNER_ME, true],
    ['Finance', FINANCE_ME, false],
  ])('AC3_2027_without_target_shows_hedef_girilmedi_%s', async (_role, me, owner) => {
    mockFetch({
      'GET /api/me': () => json(200, me),
      [TARGETS_CURRENT_URL]: () => json(200, { ...TARGETS_2027, canEdit: owner }),
    });
    renderApp('/hedefler', { signedIn: true });

    expect(await screen.findByRole('heading', { name: '2027 için hedef girilmedi' })).toBeInTheDocument();
    expect(screen.queryByRole('table')).not.toBeInTheDocument();
    if (owner) {
      expect(screen.getByRole('button', { name: 'Hedefleri gir' })).toBeInTheDocument();
    } else {
      expect(screen.queryByRole('button', { name: 'Hedefleri gir' })).not.toBeInTheDocument();
      expect(screen.getByText('Hedefleri kurum sahibi girer.')).toBeInTheDocument();
    }
  });
});
