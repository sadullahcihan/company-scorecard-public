import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import { ConfirmDialog } from './ConfirmDialog';
import { Dialog } from './Dialog';

function FormHarness() {
  const [open, setOpen] = useState(false);
  return (
    <div>
      <button type="button">Önceki düğme</button>
      <button type="button" onClick={() => setOpen(true)}>
        Diyaloğu aç
      </button>
      <Dialog
        open={open}
        title="Yeni kayıt"
        onClose={() => setOpen(false)}
        footer={
          <>
            <button type="button" onClick={() => setOpen(false)}>
              Vazgeç
            </button>
            <button type="button">Kaydet</button>
          </>
        }
      >
        <label htmlFor="title">Başlık</label>
        <input id="title" />
        <label htmlFor="amount">Tutar</label>
        <input id="amount" />
      </Dialog>
    </div>
  );
}

async function openForm() {
  const user = userEvent.setup();
  render(<FormHarness />);
  await user.click(screen.getByRole('button', { name: 'Diyaloğu aç' }));
  return user;
}

describe('Dialog and ConfirmDialog', () => {
  it('AC7_focus_moves_into_the_dialog', async () => {
    await openForm();
    const dialog = screen.getByRole('dialog', { name: 'Yeni kayıt' });
    expect(dialog).toHaveAttribute('aria-modal', 'true');
    expect(screen.getByLabelText('Başlık')).toHaveFocus();
  });

  it('AC7_tab_stays_inside', async () => {
    const user = await openForm();
    const order = ['Başlık', 'Tutar', 'Vazgeç', 'Kaydet', 'Başlık'];
    const focusedName = () => {
      const element = document.activeElement;
      return element instanceof HTMLInputElement ? (element.labels?.[0]?.textContent ?? '') : element?.textContent;
    };
    const seen = [focusedName()];
    for (let i = 1; i < order.length; i++) {
      await user.tab();
      seen.push(focusedName());
    }
    expect(seen).toEqual(order);

    await user.tab({ shift: true });
    expect(screen.getByRole('button', { name: 'Kaydet' })).toHaveFocus();
    expect(screen.getByRole('dialog')).toContainElement(document.activeElement as HTMLElement);
  });

  it('AC7_escape_closes_and_focus_returns_to_opener', async () => {
    const user = await openForm();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Diyaloğu aç' })).toHaveFocus();

    await user.click(screen.getByRole('button', { name: 'Diyaloğu aç' }));
    await user.click(screen.getByRole('button', { name: 'Vazgeç' }));
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Diyaloğu aç' })).toHaveFocus();
  });

  it('AC7_escape_and_tab_work_when_focus_left_the_dialog', async () => {
    const user = await openForm();
    (document.activeElement as HTMLElement).blur(); // e.g. a click on the backdrop
    expect(document.body).toHaveFocus();

    await user.tab();
    expect(screen.getByRole('dialog')).toContainElement(document.activeElement as HTMLElement);

    (document.activeElement as HTMLElement).blur();
    await user.keyboard('{Escape}');
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
  });

  it('AC7_confirm_dialog_is_alertdialog_with_danger_action', async () => {
    const onConfirm = vi.fn();
    const onCancel = vi.fn();
    const user = userEvent.setup();
    render(
      <ConfirmDialog
        open
        title="Teklif kaybedildi olarak kapatılsın mı?"
        message="Kapanan teklif değiştirilemez."
        confirmLabel="Kapat"
        onConfirm={onConfirm}
        onCancel={onCancel}
      />,
    );

    const dialog = screen.getByRole('alertdialog', { name: 'Teklif kaybedildi olarak kapatılsın mı?' });
    expect(dialog).toHaveAccessibleDescription('Kapanan teklif değiştirilemez.');
    expect(dialog).toHaveAttribute('aria-modal', 'true');
    const cancel = screen.getByRole('button', { name: 'Vazgeç' });
    const confirm = screen.getByRole('button', { name: 'Kapat' });
    expect(cancel).toHaveFocus(); // the safe choice gets focus first
    expect(confirm).toHaveClass('btn-danger');
    expect(cancel).not.toHaveClass('btn-danger');

    await user.click(confirm);
    expect(onConfirm).toHaveBeenCalledOnce();
    await user.keyboard('{Escape}');
    expect(onCancel).toHaveBeenCalledOnce();
  });

  it('ConfirmDialog_description_includes_the_summary_and_the_message', () => {
    render(
      <ConfirmDialog
        open
        title="Gider silinsin mi?"
        message="Bu işlem geri alınamaz."
        summary={<div>Ofis kirası · 12.500 ₺</div>}
        confirmLabel="Sil"
        onConfirm={vi.fn()}
        onCancel={vi.fn()}
      />,
    );
    const dialog = screen.getByRole('alertdialog', { name: 'Gider silinsin mi?' });
    expect(dialog).toHaveAccessibleDescription('Ofis kirası · 12.500 ₺ Bu işlem geri alınamaz.');
  });

  it('ConfirmDialog_without_summary_describes_only_the_message', () => {
    render(
      <ConfirmDialog
        open
        title="Gider silinsin mi?"
        message="Bu işlem geri alınamaz."
        confirmLabel="Sil"
        onConfirm={vi.fn()}
        onCancel={vi.fn()}
      />,
    );
    const dialog = screen.getByRole('alertdialog', { name: 'Gider silinsin mi?' });
    expect(dialog).toHaveAccessibleDescription('Bu işlem geri alınamaz.');
    expect(dialog.getAttribute('aria-describedby')?.split(' ')).toHaveLength(1);
  });
});
