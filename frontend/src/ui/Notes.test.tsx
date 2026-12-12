import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { Callout } from './Callout';
import { NoteCard } from './NoteCard';

describe('NoteCard and Callout', () => {
  it('AC6_note_card_and_callout_render', () => {
    render(
      <div>
        <NoteCard title="Revizyon kuralı:">eski sürümler silinmez; teklif tek kayıt, sürümler zincir.</NoteCard>
        <Callout title="Kazanılınca ne olur?">
          Teklif işe dönüşür; sözleşme tutarı aylara dağıtılır ve hedef gerçekleşmesini beslemeye başlar.
        </Callout>
      </div>,
    );
    const [note, callout] = screen.getAllByRole('note');
    expect(note).toHaveClass('card', 'notec');
    expect(note).not.toHaveClass('callout');
    expect(note).toHaveTextContent('Revizyon kuralı: eski sürümler silinmez; teklif tek kayıt, sürümler zincir.');
    expect(screen.getByText('Revizyon kuralı:').tagName).toBe('B');

    expect(callout).toHaveClass('callout');
    expect(callout).not.toHaveClass('card');
    expect(callout).toHaveTextContent(/^Kazanılınca ne olur\? Teklif işe dönüşür/);
    expect(screen.getByText('Kazanılınca ne olur?').tagName).toBe('B');
  });
});
