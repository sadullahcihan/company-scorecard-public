import { screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { FINANCE_ME, JOB_DETAIL_006, bodyOf, json, mockFetch, renderApp } from '../../test/helpers';

const URL = 'GET /api/jobs/by-number/IS-006';

describe('TermDialog', () => {
  it('AC7_term_change_sends_the_days_and_the_line_shows_the_new_term', async () => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({
      'GET /api/me': () => json(200, FINANCE_ME),
      [URL]: () => json(200, JOB_DETAIL_006),
      'PUT /api/jobs/j-006/payment-term': () => json(200, { ...JOB_DETAIL_006, version: 6, paymentTermDays: 45 }),
    });
    renderApp('/isler/IS-006', { signedIn: true });
    expect(await screen.findByText(/fatura tarihi \+ 30 gün/)).toBeInTheDocument();

    await user.click(screen.getByRole('button', { name: 'Vade gününü değiştir' }));
    const dialog = screen.getByRole('dialog', { name: 'Vade günü değiştir — İŞ-006' });
    expect(dialog).toHaveTextContent('kesilmiş faturaların vadesi değişmez');
    const field = within(dialog).getByLabelText('Vade günü (0–365)');
    expect(field).toHaveValue('30');
    await user.clear(field);
    await user.type(field, '45');
    await user.click(within(dialog).getByRole('button', { name: 'Kaydet' }));

    await waitFor(() => expect(screen.queryByRole('dialog')).not.toBeInTheDocument());
    expect(bodyOf(fetchMock, 2)).toEqual({ days: 45, version: 5 });
    expect(screen.getByText(/fatura tarihi \+ 45 gün/)).toBeInTheDocument();
  });

  it.each(['366', '-1', 'abc', ''])('AC7_term_%j_is_refused_before_anything_is_sent', async (typed) => {
    const user = userEvent.setup();
    const fetchMock = mockFetch({ 'GET /api/me': () => json(200, FINANCE_ME), [URL]: () => json(200, JOB_DETAIL_006) });
    renderApp('/isler/IS-006', { signedIn: true });
    await user.click(await screen.findByRole('button', { name: 'Vade gününü değiştir' }));
    const dialog = screen.getByRole('dialog');
    const field = within(dialog).getByLabelText('Vade günü (0–365)');
    await user.clear(field);
    if (typed !== '') await user.type(field, typed);

    await user.click(within(dialog).getByRole('button', { name: 'Kaydet' }));

    expect(await within(dialog).findByText('Vade günü 0 ile 365 arasında olmalı.')).toBeInTheDocument();
    expect(fetchMock).toHaveBeenCalledTimes(2);
  });
});
