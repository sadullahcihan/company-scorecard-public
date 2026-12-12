import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { KarneResponse, KarneTarget } from '../../api/types';
import { KARNE_MONTH, KARNE_QUARTER, KARNE_YEAR } from '../../test/helpers';
import { TargetBand, TargetBandSkeleton } from './TargetBand';

const QUARTER = KARNE_QUARTER.period;
const band = () => screen.getByRole('region', { name: 'Hedefe göre durum' });
const bar = () => screen.queryByRole('progressbar', { name: 'Hedef gerçekleşme' });

function renderBand(target: KarneTarget, period: KarneResponse['period'] = QUARTER) {
  return render(<TargetBand target={target} period={period} />);
}

describe('TargetBand (spec 0016, requirement 9)', () => {
  it('AC9_texts_bar_tag', () => {
    renderBand(KARNE_QUARTER.target!);

    expect(band()).toHaveTextContent('Bu çeyrek hedefi → tahsil edilen');
    expect(band()).toHaveTextContent('₺900K→₺680K');
    expect(screen.getByRole('img', { name: 'hedef, tahsil edilen' })).toHaveTextContent('→');
    expect(band()).toHaveTextContent('%76gerçekleşme');
    expect(band()).toHaveTextContent('Kalan ₺220K · 22 gün kaldı (bugün dahil)');
    expect(band()).toHaveTextContent('Tahsilat tarihine göre · iptal edilen tahsilatlar hariç · KDV hariç');
    expect(screen.getByText('hedef dönem içinde değişti')).toBeInTheDocument();
    expect(bar()).toHaveAttribute('aria-valuenow', '76');
    expect(bar()).toHaveAttribute('aria-valuetext', 'yüzde 76');
    expect(bar()!.querySelector('span')).toHaveStyle({ width: '76%' });
    expect(band().querySelector('a, button')).toBeNull();
  });

  it('AC9_month_and_year_labels_and_no_tag', () => {
    const { unmount } = renderBand(KARNE_MONTH.target!, KARNE_MONTH.period);
    expect(band()).toHaveTextContent('Aralık hedefi → tahsil edilen');
    expect(band()).toHaveTextContent('₺320K→₺30K');
    expect(band()).toHaveTextContent('%9');
    expect(band()).toHaveTextContent('Kalan ₺290K · 22 gün kaldı (bugün dahil)');
    expect(screen.queryByText('hedef dönem içinde değişti')).not.toBeInTheDocument();
    unmount();

    renderBand({ ...KARNE_YEAR.target!, daysLeft: 1 }, KARNE_YEAR.period);
    expect(band()).toHaveTextContent('2026 hedefi → tahsil edilen');
    expect(band()).toHaveTextContent('₺2,67M→₺2,41M');
    expect(band()).toHaveTextContent('%90');
    expect(band()).toHaveTextContent('1 gün kaldı (bugün dahil)');
  });

  it('AC10_states_skeleton', () => {
    // Exceeded: full bar, percent over 100, "aşıldı".
    const { unmount: u1 } = renderBand(
      {
        ...KARNE_MONTH.target!,
        collected: 358000,
        percent: 112,
        remaining: null,
        exceededBy: 38000,
        state: 'EXCEEDED',
      },
      KARNE_MONTH.period,
    );
    expect(band()).toHaveTextContent('Hedef ₺38K aşıldı · 22 gün kaldı (bugün dahil)');
    expect(band()).toHaveTextContent('%112');
    expect(bar()).toHaveAttribute('aria-valuenow', '100');
    expect(bar()).toHaveAttribute('aria-valuetext', 'yüzde 112');
    expect(band()).not.toHaveTextContent('Kalan');
    u1();

    // Reached.
    const { unmount: u2 } = renderBand(
      { ...KARNE_MONTH.target!, collected: 320000, percent: 100, remaining: 0, state: 'REACHED' },
      KARNE_MONTH.period,
    );
    expect(band()).toHaveTextContent('Hedefe ulaşıldı');
    expect(band()).toHaveTextContent('%100');
    u2();

    // A month without target in the quarter.
    const { unmount: u3 } = renderBand({
      ...KARNE_QUARTER.target!,
      amount: 580000,
      percent: 117,
      remaining: null,
      exceededBy: 100000.5,
      state: 'EXCEEDED',
      changedDuringPeriod: false,
      monthsWithoutTarget: [12],
    });
    expect(band()).toHaveTextContent('₺580K→₺680K');
    expect(band()).toHaveTextContent('Hedef ₺100K aşıldı · Aralık için hedef yok — hedef 2 ayın toplamı');
    u3();

    // No target in the period: no percentage, no bar.
    const { unmount: u4 } = renderBand({
      amount: null,
      collected: 680000.5,
      percent: null,
      remaining: null,
      exceededBy: null,
      state: 'NO_TARGET',
      daysLeft: 22,
      changedDuringPeriod: false,
      monthsWithoutTarget: [10, 11, 12],
    });
    expect(band()).toHaveTextContent('Bu çeyrek hedefi');
    expect(band()).toHaveTextContent('Hedef girilmedi');
    expect(band()).toHaveTextContent(
      'Bu dönemde tahsil edilen ₺680K · Hedefleri kurum sahibi Hedefler menüsünden girer.',
    );
    expect(band()).not.toHaveTextContent('%');
    expect(bar()).toBeNull();
    u4();

    // ₺0 target: "Hedef ₺0", no percentage, no bar.
    const { unmount: u5 } = renderBand({
      amount: 0,
      collected: 1000,
      percent: null,
      remaining: null,
      exceededBy: null,
      state: 'ZERO_TARGET',
      daysLeft: 22,
      changedDuringPeriod: true,
      monthsWithoutTarget: [],
    });
    expect(band()).toHaveTextContent('Hedef ₺0');
    expect(band()).not.toHaveTextContent('%');
    expect(bar()).toBeNull();
    u5();

    render(<TargetBandSkeleton />);
    expect(band()).toHaveAttribute('aria-busy', 'true');
    expect(band().querySelectorAll('.sk')).toHaveLength(4);
    expect(band()).not.toHaveTextContent('₺');
  });

  it('AC11_renders_as_given', () => {
    // A response whose percentage does not match its parts is shown as given; nothing is recomputed.
    renderBand({ ...KARNE_QUARTER.target!, amount: 900000, collected: 680000.5, percent: 12, remaining: 5 });
    expect(band()).toHaveTextContent('%12');
    expect(band()).toHaveTextContent('Kalan ₺5 ·');
    expect(bar()).toHaveAttribute('aria-valuenow', '12');
  });
});
