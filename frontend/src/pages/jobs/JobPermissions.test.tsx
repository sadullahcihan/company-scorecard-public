import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import {
  FINANCE_ME,
  JOB_DETAIL_006,
  JOB_DETAIL_006_INVOICED,
  JOB_DETAIL_NO_PLAN,
  OWNER_ME,
  SALES_ME,
  VIEWER_ME,
  json,
  mockFetch,
  renderApp,
} from '../../test/helpers';

const URL = 'GET /api/jobs/by-number/IS-006';

describe('Job permissions', () => {
  it.each([
    ['Sales', SALES_ME],
    ['Viewer', VIEWER_ME],
  ])('AC15_write_actions_absent_for_%s', async (_role, me) => {
    mockFetch({ 'GET /api/me': () => json(200, me), [URL]: [() => json(200, JOB_DETAIL_006)] });
    const { unmount } = renderApp('/isler/IS-006', { signedIn: true });
    await screen.findByRole('heading', { name: /İŞ-006/ });
    expect(screen.queryByRole('button', { name: 'Planı düzenle' })).not.toBeInTheDocument();
    unmount();

    // Every money action is absent too: invoice, collection, corrections, term (they exist for Owner and Finance only).
    mockFetch({ 'GET /api/me': () => json(200, me), [URL]: () => json(200, JOB_DETAIL_006_INVOICED) });
    const money = renderApp('/isler/IS-006', { signedIn: true });
    await screen.findByRole('heading', { name: /İŞ-006/ });
    expect(screen.getByText(/Havale, 1. kısım/)).toBeInTheDocument(); // the facts are visible to read
    expect(screen.queryByRole('button', { name: /^Fatura kes/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /^Tahsilat ekle/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: /düzelt/ })).not.toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Vade gününü değiştir' })).not.toBeInTheDocument();
    expect(screen.getByText(/fatura tarihi \+ 30 gün/)).toBeInTheDocument();
    money.unmount();

    mockFetch({ 'GET /api/me': () => json(200, me), [URL]: () => json(200, JOB_DETAIL_NO_PLAN) });
    renderApp('/isler/IS-006', { signedIn: true });
    await screen.findByRole('heading', { name: 'Bu iş için gelir planı yok' });
    expect(screen.queryByRole('button', { name: 'Plan oluştur' })).not.toBeInTheDocument();
  });

  it.each([
    ['Owner', OWNER_ME],
    ['Finance', FINANCE_ME],
  ])('AC15_write_actions_present_for_%s', async (_role, me) => {
    mockFetch({ 'GET /api/me': () => json(200, me), [URL]: () => json(200, JOB_DETAIL_006) });
    renderApp('/isler/IS-006', { signedIn: true });

    expect(await screen.findByRole('button', { name: 'Planı düzenle' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Fatura kes — Peşinat' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Vade gününü değiştir' })).toBeInTheDocument();
  });

  it.each([
    ['Owner', OWNER_ME],
    ['Finance', FINANCE_ME],
  ])('AC15_money_actions_present_for_%s', async (_role, me) => {
    mockFetch({ 'GET /api/me': () => json(200, me), [URL]: () => json(200, JOB_DETAIL_006_INVOICED) });
    renderApp('/isler/IS-006', { signedIn: true });

    expect(await screen.findByRole('button', { name: 'Tahsilat ekle — Peşinat' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: /^Tahsilatı düzelt/ })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Faturayı düzelt — FT-2026-118' })).toBeInTheDocument();
  });
});
