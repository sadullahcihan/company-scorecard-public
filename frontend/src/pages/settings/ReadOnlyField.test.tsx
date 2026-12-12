import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ReadOnlyField } from './ReadOnlyField';

describe('ReadOnlyField', () => {
  it('AC1_fact_is_readonly_labelled_focusable_with_the_degistirilemez_tag', () => {
    render(
      <ReadOnlyField
        id="f-tz"
        label="Saat dilimi"
        value="Europe/Istanbul (UTC+03:00)"
        hint="Bugün ve dönem sınırları bu saat diliminde hesaplanır."
      />,
    );

    const input = screen.getByLabelText('Saat dilimi');
    expect(input).toHaveValue('Europe/Istanbul (UTC+03:00)');
    expect(input).toHaveAttribute('readonly');
    expect(input).not.toBeDisabled();
    expect(input).toHaveAccessibleDescription('Bugün ve dönem sınırları bu saat diliminde hesaplanır.');
    expect(screen.getByText('değiştirilemez')).toHaveClass('info-tag');

    input.focus();
    expect(input).toHaveFocus();
  });
});
