import { render, screen, within } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { HISTORY_2026 } from '../../test/targetsFixtures';
import { TargetHistory } from './TargetHistory';

describe('TargetHistory (spec 0016, requirement 6)', () => {
  it('AC6_groups_tag_disclosure_over_three', () => {
    const { container } = render(<TargetHistory year={2026} history={HISTORY_2026} timeZone="Europe/Istanbul" />);

    expect(screen.getByRole('heading', { name: 'Değişiklik geçmişi — 2026' })).toBeInTheDocument();
    const groups = [...container.querySelectorAll('.hg')] as HTMLElement[];
    expect(groups).toHaveLength(3);
    // Newest first, organization time (UTC+3), actor's name (also a deactivated one).
    expect(groups[0]!.querySelector('.hd')).toHaveTextContent('20.11.2026 14:05 · Selim Boreas');
    expect(groups[0]).toHaveTextContent('Aralık: ₺300.000 → ₺320.000');
    expect(within(groups[0]!).queryByText('ay başladıktan sonra')).not.toBeInTheDocument();
    expect(groups[1]!.querySelector('.hd')).toHaveTextContent('03.11.2026 09:40 · Selim Boreas');
    expect(groups[1]).toHaveTextContent('Ekim: ₺360.000 → ₺300.000');
    expect(within(groups[1]!).getByText('ay başladıktan sonra')).toBeInTheDocument();

    // Twelve changes: collapsed behind a native disclosure.
    const details = groups[2]!.querySelector('details');
    expect(details).not.toBeNull();
    expect(details).not.toHaveAttribute('open');
    expect(within(groups[2]!).getByText('12 ayın hedefi kaydedildi')).toBeInTheDocument();
    expect(groups[2]!.querySelector('.hd')).toHaveTextContent('06.01.2026 10:12 · Eski Kullanıcı');
    expect(groups[2]).toHaveTextContent('Ocak: — → ₺180.000');
    expect(screen.getByText('Her kayıt olay kaydına yazılır; geçmiş silinmez ve değiştirilemez.')).toBeInTheDocument();
  });

  it('AC6_three_changes_stay_open_and_a_cleared_month_reads_to_dash', () => {
    render(
      <TargetHistory
        year={2026}
        history={[
          {
            savedAt: '2026-12-01T09:00:00Z',
            actorName: 'Selim Boreas',
            changes: [
              { month: 1, old: 100, new: 200, afterMonthStart: true },
              { month: 2, old: 150000, new: null, afterMonthStart: true },
              { month: 3, old: null, new: 0, afterMonthStart: true },
            ],
          },
        ]}
      />,
    );

    expect(document.querySelector('details')).toBeNull();
    expect(screen.getByText(/Şubat: ₺150.000 →/).parentElement).toHaveTextContent('Şubat: ₺150.000 → —');
    expect(screen.getByText(/Mart: — →/).parentElement).toHaveTextContent('Mart: — → ₺0');
  });
});
