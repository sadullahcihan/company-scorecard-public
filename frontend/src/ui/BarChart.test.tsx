import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { BarChart, type ChartMonth } from './BarChart';

const Q4: ChartMonth[] = [
  { label: 'Eki', name: 'Ekim', target: 520000, actual: 480000 },
  { label: 'Kas', name: 'Kasım', target: 540000, actual: 610000 },
  { label: 'Ara', name: 'Aralık', target: 540000, actual: null },
];

function renderChart(months: ChartMonth[] = Q4) {
  return render(
    <BarChart
      title="Hedef vs gerçekleşen — Q4"
      months={months}
      footnote="Tahsil edilen gelir · KDV hariç"
      empty={{
        title: 'Bu dönem için veri yok',
        message: 'Hedef girildiğinde ve iş gelirleri tahsil edildikçe grafik dolar.',
      }}
    />,
  );
}

const bars = (series: 'target' | 'actual', scope: ParentNode = document) =>
  Array.from(scope.querySelectorAll<SVGRectElement>(`rect[data-series="${series}"]`));
const height = (rect: SVGRectElement | undefined) => Number(rect?.getAttribute('height'));

describe('BarChart', () => {
  it('AC5_draws_target_and_actual_per_month', () => {
    renderChart();
    const chart = screen.getByRole('img', { name: 'Hedef ve gerçekleşen, aylık' });
    expect(chart.tagName.toLowerCase()).toBe('svg');

    const targets = bars('target');
    const actuals = bars('actual');
    expect(targets).toHaveLength(3);
    expect(actuals).toHaveLength(2);
    targets.forEach((rect) => expect(rect).toHaveAttribute('fill', '#cbd5e1'));
    actuals.forEach((rect) => expect(rect).toHaveAttribute('fill', '#2563eb'));
    // Heights are proportional to the given values.
    expect(height(targets[0]) / height(actuals[0])).toBeCloseTo(520 / 480, 2);
    expect(height(actuals[1]) / height(targets[1])).toBeCloseTo(610 / 540, 2);
    expect(height(targets[1])).toBe(height(targets[2]));
    expect(['Eki', 'Kas', 'Ara'].every((m) => within(chart).getByText(m))).toBe(true);

    expect(screen.getByText('Hedef', { selector: '.legend span' })).toBeInTheDocument();
    expect(screen.getByText('Gerçekleşen', { selector: '.legend span' })).toBeInTheDocument();
    expect(screen.getByText('Tahsil edilen gelir · KDV hariç')).toHaveClass('footnote');
  });

  it('AC5_missing_actual_draws_no_bar', () => {
    const { container } = renderChart();
    const december = container.querySelector('g[data-month="Ara"]');
    expect(december).not.toBeNull();
    expect(bars('target', december!)).toHaveLength(1);
    expect(bars('actual', december!)).toHaveLength(0);
    const zeroActual = renderChart([{ label: 'Oca', name: 'Ocak', target: 100000, actual: 0 }]);
    expect(bars('actual', zeroActual.container)).toHaveLength(1);
  });

  it('AC5_description_and_table_list_the_same_values', async () => {
    const user = userEvent.setup();
    renderChart();
    const chart = screen.getByRole('img', { name: 'Hedef ve gerçekleşen, aylık' });
    const description =
      'Ekim hedef ₺520K, gerçekleşen ₺480K; Kasım hedef ₺540K, gerçekleşen ₺610K; Aralık hedef ₺540K, gerçekleşen henüz yok.';
    expect(chart).toHaveAccessibleDescription(description);

    await user.click(screen.getByText('Tablo olarak göster'));
    const table = screen.getByRole('table', { name: 'Hedef vs gerçekleşen — Q4' });
    const rows = within(table)
      .getAllByRole('row')
      .map((row) =>
        within(row)
          .getAllByRole(row.querySelector('th[scope="col"]') ? 'columnheader' : 'cell')
          .map((cell) => cell.textContent),
      );
    expect(rows).toEqual([
      ['Ay', 'Hedef', 'Gerçekleşen'],
      ['Ekim', '₺520K', '₺480K'],
      ['Kasım', '₺540K', '₺610K'],
      ['Aralık', '₺540K', '—'],
    ]);
    for (const [month, target, actual] of rows.slice(1)) {
      expect(description).toContain(`${month} hedef ${target}, gerçekleşen ${actual === '—' ? 'henüz yok' : actual}`);
    }
  });

  it('AC5_empty_state_renders', () => {
    renderChart([]);
    expect(screen.getByRole('heading', { name: 'Bu dönem için veri yok' })).toBeInTheDocument();
    expect(screen.getByText(/Hedef girildiğinde/)).toBeInTheDocument();
    expect(screen.getByText('Hedef vs gerçekleşen — Q4')).toBeInTheDocument();
    expect(screen.queryByRole('img')).not.toBeInTheDocument();
    expect(screen.queryByText('Tablo olarak göster')).not.toBeInTheDocument();
  });
});

describe('BarChart single series (spec 0008)', () => {
  const WON: ChartMonth[] = [
    { label: 'Oca', name: 'Ocak', actual: 210000 },
    { label: 'Şub', name: 'Şubat', actual: 0 },
    { label: 'Mar', name: 'Mart', actual: 340000 },
    { label: 'Nis', name: 'Nisan', actual: null },
  ];

  function renderWon(months: ChartMonth[] = WON) {
    return render(
      <BarChart
        title="Kazanılan tutar — 2026, aylık"
        months={months}
        showTarget={false}
        actualLabel="Kazanılan"
        footnote="Kapanış tarihine göre · KDV hariç"
        empty={{
          title: 'Bu yıl kazanılan teklif yok',
          message: 'Bir teklif kazanıldı olarak kapatıldığında grafik dolar.',
        }}
      />,
    );
  }

  it('AC6_single_series_names_only_Kazanilan', async () => {
    const user = userEvent.setup();
    const { container } = renderWon();

    // One centred series, no target bar anywhere.
    expect(bars('target')).toHaveLength(0);
    const actuals = bars('actual');
    expect(actuals).toHaveLength(3); // the null month (not come yet) has no bar; ₺0 keeps a zero-height one
    expect(height(actuals[1])).toBe(0);
    expect(height(actuals[0]) / height(actuals[2])).toBeCloseTo(210 / 340, 2);
    const march = container.querySelector('g[data-month="Mar"]');
    const x = Number(bars('actual', march!)[0]?.getAttribute('x'));
    const width = Number(bars('actual', march!)[0]?.getAttribute('width'));
    const label = Number(march?.querySelector('text')?.getAttribute('x'));
    expect(x + width / 2).toBeCloseTo(label, 5); // centred over its month label

    // Legend, description and table name only "Kazanılan".
    const legend = container.querySelector('.legend');
    expect(legend).toHaveTextContent('Kazanılan');
    expect(legend).toHaveTextContent('Kapanış tarihine göre · KDV hariç');
    expect(legend).not.toHaveTextContent('Hedef');
    const chart = screen.getByRole('img', { name: 'Kazanılan tutar, aylık' });
    expect(chart).toHaveAccessibleDescription(
      'Ocak kazanılan ₺210K; Şubat kazanılan ₺0; Mart kazanılan ₺340K; Nisan kazanılan henüz yok.',
    );
    expect(chart.getAttribute('aria-describedby')).toBeTruthy();
    expect(chart.textContent).not.toMatch(/hedef/i);

    await user.click(screen.getByText('Tablo olarak göster'));
    const table = screen.getByRole('table', { name: 'Kazanılan tutar — 2026, aylık' });
    const rows = within(table)
      .getAllByRole('row')
      .map((row) =>
        within(row)
          .getAllByRole(row.querySelector('th[scope="col"]') ? 'columnheader' : 'cell')
          .map((cell) => cell.textContent),
      );
    expect(rows).toEqual([
      ['Ay', 'Kazanılan'],
      ['Ocak', '₺210K'],
      ['Şubat', '₺0'],
      ['Mart', '₺340K'],
      ['Nisan', '—'],
    ]);
    expect(screen.queryByText('Hedef')).not.toBeInTheDocument();
  });

  it('AC6_default_props_keep_target_series', () => {
    renderChart();
    // Without the new props the chart is the target-vs-actual chart of spec 0007.
    expect(screen.getByRole('img', { name: 'Hedef ve gerçekleşen, aylık' })).toBeInTheDocument();
    expect(bars('target')).toHaveLength(3);
    expect(bars('actual')).toHaveLength(2);
    expect(screen.getByText('Hedef', { selector: '.legend span' })).toBeInTheDocument();
    expect(screen.getByText('Gerçekleşen', { selector: '.legend span' })).toBeInTheDocument();
  });

  it('AC6_single_series_all_null_months_show_the_empty_message', () => {
    renderWon(WON.map((m) => ({ ...m, actual: null })));
    expect(screen.getByRole('heading', { name: 'Bu yıl kazanılan teklif yok' })).toBeInTheDocument();
    expect(screen.queryByRole('img')).not.toBeInTheDocument();
  });
});

describe('BarChart pair geometry (spec 0016, VERIFY V1-1)', () => {
  // Spec 0016 VERIFY V1-1: 12 grouped months (Hedefler, a year) must not overlap; a quarter keeps 44px bars.
  const LABELS = ['Oca', 'Şub', 'Mar', 'Nis', 'May', 'Haz', 'Tem', 'Ağu', 'Eyl', 'Eki', 'Kas', 'Ara'];
  const YEAR: ChartMonth[] = LABELS.map((label, i) => ({
    label,
    name: label,
    target: 200000 + i * 10000,
    actual: i < 11 ? 150000 + i * 12000 : null,
  }));
  const num = (el: Element | null | undefined, attr: string) => Number(el?.getAttribute(attr));
  const AXIS_LEFT = 50;
  const AXIS_RIGHT = 610;

  it('V1_1_twelve_month_pairs_sit_side_by_side_inside_their_slot', () => {
    const { container } = renderChart(YEAR);
    const slot = (AXIS_RIGHT - AXIS_LEFT) / 12;
    const groups = Array.from(container.querySelectorAll('g[data-month]'));
    expect(groups).toHaveLength(12);
    let previousRight = AXIS_LEFT;
    groups.forEach((g, i) => {
      const target = g.querySelector('rect[data-series="target"]');
      const actual = g.querySelector('rect[data-series="actual"]');
      const tx = num(target, 'x');
      const tw = num(target, 'width');
      expect(tw).toBeGreaterThan(10);
      expect(tw).toBeLessThan(slot / 2);
      // Inside its own slot, clear of the axis labels (which end left of the axis) and of the previous month.
      expect(tx).toBeGreaterThan(AXIS_LEFT + i * slot);
      expect(tx).toBeGreaterThan(previousRight);
      let right = tx + tw;
      if (actual) {
        const ax = num(actual, 'x');
        expect(num(actual, 'width')).toBe(tw);
        expect(ax).toBeGreaterThan(tx + tw); // side by side, no overlap
        right = ax + num(actual, 'width');
      }
      expect(right).toBeLessThan(AXIS_LEFT + (i + 1) * slot);
      // The month label is centred under the pair.
      const label = num(g.querySelector('text'), 'x');
      expect(label).toBeGreaterThan(tx);
      expect(label).toBeLessThan(tx + 2 * tw + 4);
      previousRight = right;
    });
    expect(previousRight).toBeLessThan(AXIS_RIGHT);
  });

  it('V1_1_quarter_keeps_44px_bars_and_6px_gap', () => {
    const { container } = renderChart();
    const october = container.querySelector('g[data-month="Eki"]');
    const target = october?.querySelector('rect[data-series="target"]');
    const actual = october?.querySelector('rect[data-series="actual"]');
    expect(num(target, 'width')).toBe(44);
    expect(num(actual, 'width')).toBe(44);
    expect(num(actual, 'x') - (num(target, 'x') + 44)).toBe(6);
    // Centred in the first of three slots, as before.
    const slot = (AXIS_RIGHT - AXIS_LEFT) / 3;
    expect(num(target, 'x')).toBeCloseTo(AXIS_LEFT + (slot - 94) / 2, 5);
  });
});
