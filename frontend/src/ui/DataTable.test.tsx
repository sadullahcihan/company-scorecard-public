import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { DataTable, type Column } from './DataTable';

type Quote = { id: string; title: string; customer: string; amount: string };

const ROWS: Quote[] = [
  { id: 'TKF-2026-041', title: 'Depo Otomasyon Sistemi', customer: 'Vega Lojistik', amount: '₺395.000' },
  { id: 'TKF-2026-044', title: 'Yıllık Bakım Sözleşmesi', customer: 'Kuzey Enerji', amount: '₺480.000' },
];

const COLUMNS: Column<Quote>[] = [
  { key: 'title', header: 'Teklif', render: (row) => row.title },
  { key: 'customer', header: 'Müşteri', render: (row) => row.customer },
  { key: 'amount', header: 'Tutar', render: (row) => row.amount, amount: true },
];

function renderTable(props: Partial<Parameters<typeof DataTable<Quote>>[0]> = {}) {
  return render(
    <DataTable<Quote>
      caption="Örnek tablo"
      columns={COLUMNS}
      rows={ROWS}
      rowKey={(row) => row.id}
      rowLabel={(row) => row.title}
      {...props}
    />,
  );
}

describe('DataTable', () => {
  it('AC1_renders_headers_rows_and_total_row', () => {
    renderTable({ total: { title: 'Toplam', amount: '₺875.000' }, defaultSelectedKey: 'TKF-2026-041' });

    const table = screen.getByRole('table', { name: 'Örnek tablo' });
    expect(
      within(table)
        .getAllByRole('columnheader')
        .map((th) => th.textContent),
    ).toEqual(['Teklif', 'Müşteri', 'Tutar']);
    const rows = within(table).getAllByRole('row');
    expect(rows).toHaveLength(4); // header, two rows, total
    expect(rows[1]).toHaveTextContent('Depo Otomasyon SistemiVega Lojistik₺395.000');
    expect(rows[1]).toHaveAttribute('aria-selected', 'true');
    expect(rows[1]).toHaveClass('sel');
    expect(rows[2]).toHaveAttribute('aria-selected', 'false');
    expect(rows[3]).toHaveClass('tot');
    expect(rows[3]).not.toHaveAttribute('tabindex');
    expect(within(rows[3]!).getByText('Toplam')).toBeInTheDocument();
    expect(within(rows[3]!).getByText('₺875.000')).toHaveClass('amt');
    expect(within(rows[1]!).getByText('₺395.000')).toHaveClass('amt');
  });

  it('AC1_tab_reaches_a_row_and_enter_selects_and_announces_it', async () => {
    const onSelect = vi.fn();
    const user = userEvent.setup();
    renderTable({ onSelect });
    const rows = screen.getAllByRole('row');

    await user.tab();
    expect(rows[1]).toHaveFocus();
    await user.tab();
    expect(rows[2]).toHaveFocus();
    expect(rows[2]).toHaveAttribute('aria-selected', 'false');

    await user.keyboard('{Enter}');
    expect(rows[2]).toHaveAttribute('aria-selected', 'true');
    expect(rows[1]).toHaveAttribute('aria-selected', 'false');
    expect(onSelect).toHaveBeenCalledWith(ROWS[1]);
    const live = screen.getByRole('status');
    expect(live).toHaveAttribute('aria-live', 'polite');
    expect(live).toHaveTextContent('Seçildi: Yıllık Bakım Sözleşmesi');
  });

  it('AC1_loading_renders_skeleton_rows', () => {
    const { container } = renderTable({ loading: true });

    const table = screen.getByRole('table', { name: 'Örnek tablo' });
    expect(table).toHaveAttribute('aria-busy', 'true');
    expect(within(table).getAllByRole('columnheader')).toHaveLength(3);
    expect(within(table).queryByText('Depo Otomasyon Sistemi')).not.toBeInTheDocument();
    const skeletonRows = container.querySelectorAll('tbody tr');
    expect(skeletonRows).toHaveLength(4);
    skeletonRows.forEach((row) => expect(row).toHaveAttribute('aria-hidden', 'true'));
    expect(container.querySelectorAll('tbody .sk')).toHaveLength(12);
    expect(screen.getByText('Tablo yükleniyor')).toHaveClass('sr-only');
  });

  it('AC1_empty_renders_message_and_action', async () => {
    const onAction = vi.fn();
    const user = userEvent.setup();
    renderTable({
      rows: [],
      empty: {
        title: 'Kayıt yok',
        message: 'Boş durum mesajı ve isteğe bağlı birincil işlem tablo içinde.',
        action: { label: '+ Yeni kayıt', onClick: onAction },
      },
    });

    const table = screen.getByRole('table', { name: 'Örnek tablo' });
    expect(within(table).getByRole('heading', { name: 'Kayıt yok' })).toBeInTheDocument();
    expect(within(table).getByText(/Boş durum mesajı/)).toBeInTheDocument();
    expect(within(table).getAllByRole('cell')[0]).toHaveAttribute('colspan', '3');
    await user.click(within(table).getByRole('button', { name: '+ Yeni kayıt' }));
    expect(onAction).toHaveBeenCalledOnce();
  });
});
