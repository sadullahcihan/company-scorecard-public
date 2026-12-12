import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import type { JobDetail } from '../../api/types';
import {
  JOB_DETAIL_006,
  JOB_DETAIL_NO_PLAN,
  OWNER_ME,
  VIEWER_ME,
  deferred,
  json,
  jobList,
  jobItem,
  mockFetch,
  planItem,
  problem,
  renderApp,
  type Handler,
} from '../../test/helpers';

const URL = 'GET /api/jobs/by-number/IS-006';

function routes(job: JobDetail | null, extra: Record<string, Handler | Handler[]> = {}) {
  return {
    'GET /api/me': () => json(200, OWNER_ME),
    [URL]: () => (job === null ? problem(404, 'Not Found') : json(200, job)),
    ...extra,
  };
}

const INVOICED: JobDetail = {
  ...JOB_DETAIL_006,
  invoicedAmount: 118500,
  collectedAmount: 50000,
  remainingAmount: 345000,
  overdueAmount: 68500,
  hasOverdue: true,
  planItems: [
    planItem({
      state: 'PARTIALLY_COLLECTED',
      collectedAmount: 50000,
      remainingAmount: 68500,
      invoices: [
        {
          id: 'inv-1',
          number: 'FT-2026-118',
          invoiceDate: '2026-11-01',
          amount: 118500,
          paymentTermDays: 30,
          dueDate: '2026-12-01',
          collectedAmount: 50000,
          remainingAmount: 68500,
          isOverdue: true,
          overdueDays: 6,
          createdBy: { id: 'u-selim', fullName: 'Selim Boreas' },
          cancelled: null,
          collections: [],
        },
      ],
    }),
    ...JOB_DETAIL_006.planItems.slice(1),
  ],
};

describe('JobDetailPage', () => {
  it('AC9_header_figures_plan_rows_and_sum_row_follow_the_server', async () => {
    mockFetch(routes(INVOICED));
    renderApp('/isler/IS-006', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'İŞ-006 · Depo Otomasyon Sistemi' })).toBeInTheDocument();
    expect(screen.getByText(/Vega Lojistik/)).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'TKF-2026-041' })).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'TKF-2026-041' }).closest('p')).toHaveTextContent('Tüm tutarlar KDV hariç'); // B-30
    expect([...document.querySelectorAll('.hero .fig')].map((n) => n.textContent)).toEqual([
      '₺395.000',
      '₺118.500',
      '₺50.000',
      '₺68.500',
    ]);
    const table = screen.getByRole('table', { name: 'Gelir planı' });
    expect(
      within(table)
        .getAllByRole('columnheader')
        .map((h) => h.textContent),
    ).toEqual(['Kalem', 'Tutar', 'Fatura', 'Tahsil edilen', 'Kalan', 'Durum']);
    const first = within(table).getByText('Peşinat').closest('tr')!;
    expect(within(first).getByText('KISMEN TAHSİL')).toBeInTheDocument();
    expect(within(first).getByText('GECİKTİ')).toBeInTheDocument();
    expect(first).toHaveTextContent('FT-2026-118');
    expect(first).toHaveTextContent('6 gün gecikti');
    expect(within(within(table).getByText('Bakiye').closest('tr')!).getByText('PLANLANDI')).toBeInTheDocument();
    expect(within(table).getByText('Plan toplamı').closest('tr')).toHaveTextContent('sözleşmeyle eşit ✓');
    expect(screen.getByRole('heading', { name: 'Geçmiş' }).closest('section')).toHaveTextContent(
      'Plan kaydedildi · 3 kalem',
    );
    expect(screen.getByRole('heading', { name: 'Geçmiş' }).closest('section')).toHaveTextContent('· Sistem');
  });

  it('AC12_loading_then_content', async () => {
    const pending = deferred<Response>();
    mockFetch(routes(null, { [URL]: () => pending.promise }));
    renderApp('/isler/IS-006', { signedIn: true });

    expect(await screen.findByText('İş yükleniyor')).toBeInTheDocument();
    pending.resolve(json(200, JOB_DETAIL_006));
    expect(await screen.findByRole('heading', { name: /İŞ-006/ })).toBeInTheDocument();
  });

  it('AC12_no_plan_offers_creating_one_to_writers', async () => {
    const user = userEvent.setup();
    mockFetch(routes(JOB_DETAIL_NO_PLAN));
    renderApp('/isler/IS-006', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'Bu iş için gelir planı yok' })).toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Plan oluştur' }));
    expect(screen.getByRole('form', { name: 'Planı düzenle' })).toBeInTheDocument();
  });

  it('AC12_unknown_number_is_a_friendly_not_found', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/jobs/by-number/IS-999': () => problem(404, 'Not Found'),
    });
    renderApp('/isler/IS-999', { signedIn: true });

    expect(await screen.findByRole('heading', { name: 'İş bulunamadı' })).toBeInTheDocument();
  });

  it('AC12_error_has_no_technical_detail_and_retry_works', async () => {
    const user = userEvent.setup();
    mockFetch(routes(null, { [URL]: [() => problem(500, 'boom'), () => json(200, JOB_DETAIL_006)] }));
    renderApp('/isler/IS-006', { signedIn: true });

    const alert = await screen.findByRole('alert');
    expect(alert).toHaveTextContent('İş şu an yüklenemedi');
    expect(alert).not.toHaveTextContent(/boom|500/);
    await user.click(within(alert).getByRole('button', { name: 'Yeniden dene' }));
    expect(await screen.findByRole('heading', { name: /İŞ-006/ })).toBeInTheDocument();
  });

  it('AC9_viewer_reads_without_write_actions', async () => {
    mockFetch(routes(JOB_DETAIL_006, { 'GET /api/me': () => json(200, VIEWER_ME) }));
    renderApp('/isler/IS-006', { signedIn: true });

    await screen.findByRole('heading', { name: /İŞ-006/ });
    expect(screen.queryByRole('button', { name: 'Planı düzenle' })).not.toBeInTheDocument();
    expect(screen.getByRole('table', { name: 'Gelir planı' })).toBeInTheDocument();
  });

  it('AC11_back_link_returns_to_the_list', async () => {
    const user = userEvent.setup();
    mockFetch(
      routes(JOB_DETAIL_006, {
        'GET /api/jobs?status=open&pageIndex=0': () => json(200, jobList([jobItem()])),
        'GET /api/quotes/responsibles': () => json(200, []),
      }),
    );
    renderApp('/isler/IS-006', { signedIn: true });

    await user.click(await screen.findByRole('link', { name: '← İşler ve Gelir' }));
    expect(window.location.pathname).toBe('/isler');
    expect(await screen.findByRole('heading', { name: /^Açık işler/ })).toBeInTheDocument();
  });

  it('CB4_no_plan_card_is_wide_without_icon_and_plan_olustur_stays_primary', async () => {
    mockFetch(routes(JOB_DETAIL_NO_PLAN));
    renderApp('/isler/IS-006', { signedIn: true });

    const card = (await screen.findByRole('heading', { name: 'Bu iş için gelir planı yok' })).closest(
      '.state',
    ) as HTMLElement;
    expect(card).toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toBeNull();
    expect(within(card).getByRole('button', { name: 'Plan oluştur' })).not.toHaveClass('btn-ghost');
  });

  it('CB4_no_plan_card_for_a_viewer_has_no_action', async () => {
    mockFetch(routes(JOB_DETAIL_NO_PLAN, { 'GET /api/me': () => json(200, VIEWER_ME) }));
    renderApp('/isler/IS-006', { signedIn: true });

    const card = (await screen.findByRole('heading', { name: 'Bu iş için gelir planı yok' })).closest(
      '.state',
    ) as HTMLElement;
    expect(card).toHaveClass('state-wide');
    expect(card.querySelector('.ico')).toBeNull();
    expect(card.querySelector('button')).toBeNull();
  });

  it('L1_no_plan_card_matches_mockup_0009_11_margin_top_0_margin_bottom_12_and_padding_26', () => {
    const css = readFileSync(resolve(process.cwd(), 'src/pages/jobs/jobs.css'), 'utf8');
    expect(css).toMatch(
      /\.jobs-heroes\s*~\s*\.state\.state-wide\s*\{[^}]*margin-top:\s*0;[^}]*margin-bottom:\s*12px;[^}]*padding:\s*26px;/,
    );
  });

  it('CB11_loading_has_plan_skeleton_card', async () => {
    const pending = deferred<Response>();
    mockFetch(routes(null, { [URL]: () => pending.promise }));
    renderApp('/isler/IS-006', { signedIn: true });

    expect(await screen.findByText('İş yükleniyor')).toBeInTheDocument();
    expect(document.querySelectorAll('.hero')).toHaveLength(4);
    const card = document.querySelector('.jobs-heroes ~ .card') as HTMLElement;
    expect(card.querySelectorAll('.sk')).toHaveLength(3);
    pending.resolve(json(200, JOB_DETAIL_006));
    expect(await screen.findByRole('heading', { name: /İŞ-006/ })).toBeInTheDocument();
  });

  it('CB11_error_and_not_found_have_is_heading', async () => {
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/jobs/by-number/IS-500': () => json(500, { title: 'boom' }),
    });
    const error = renderApp('/isler/IS-500', { signedIn: true });
    expect(await screen.findByRole('heading', { level: 1, name: 'İş' })).toBeInTheDocument();
    expect(await screen.findByRole('alert')).toHaveTextContent('İş şu an yüklenemedi');
    error.unmount();

    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/jobs/by-number/IS-999': () => problem(404, 'Not Found'),
    });
    renderApp('/isler/IS-999', { signedIn: true });
    expect(await screen.findByRole('heading', { level: 1, name: 'İş' })).toBeInTheDocument();
    expect(await screen.findByRole('heading', { level: 2, name: 'İş bulunamadı' })).toBeInTheDocument();
  });

  it('CB11_not_found_question_icon_mockup_text_and_back_button', async () => {
    const user = userEvent.setup();
    mockFetch({
      'GET /api/me': () => json(200, OWNER_ME),
      'GET /api/jobs/by-number/IS-999': () => problem(404, 'Not Found'),
      'GET /api/jobs?status=open&pageIndex=0': () => json(200, jobList([jobItem()])),
      'GET /api/quotes/responsibles': () => json(200, []),
    });
    renderApp('/isler/IS-999', { signedIn: true });

    const card = (await screen.findByRole('heading', { name: 'İş bulunamadı' })).closest('.state') as HTMLElement;
    expect(card.querySelector('.ico')).toHaveTextContent('?');
    expect(card.querySelector('.ico')).toHaveClass('ico-slate');
    expect(card).toHaveTextContent('Bu iş yok ya da bu işi görme yetkin yok.');
    const back = within(card).getByRole('button', { name: "İşler ve Gelir'e dön" });
    expect(back).toHaveClass('btn-ghost');

    await user.click(back);
    expect(window.location.pathname).toBe('/isler');
    expect(await screen.findByRole('heading', { name: /^Açık işler/ })).toBeInTheDocument();
  });
});
