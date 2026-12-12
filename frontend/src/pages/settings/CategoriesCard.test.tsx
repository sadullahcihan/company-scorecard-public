import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it } from 'vitest';
import { CategoriesCard } from './CategoriesCard';

describe('CategoriesCard', () => {
  it('AC10_links_to_giderler_no_category_controls', async () => {
    const user = userEvent.setup();
    render(<CategoriesCard />);

    expect(screen.getByRole('heading', { level: 2, name: 'Gider kategorileri' })).toBeInTheDocument();
    expect(screen.getByText('Kategoriler Giderler ekranında yönetilir')).toBeInTheDocument();

    const link = screen.getByRole('link', { name: /Giderler'e git/ });
    expect(link).toHaveAttribute('href', '/giderler');

    // The only control is the link: nothing to create, rename or delete a category with.
    expect(screen.getAllByRole('link')).toHaveLength(1);
    expect(screen.queryByRole('button')).not.toBeInTheDocument();
    expect(screen.queryByRole('textbox')).not.toBeInTheDocument();

    await user.click(link);
    expect(window.location.pathname).toBe('/giderler');
  });
});
