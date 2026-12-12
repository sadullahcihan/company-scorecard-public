import { ROUTES } from '../../router/routes';
import { navigate } from '../../router/router';
import './settings.css';

/**
 * Gider kategorileri: a pointer to where categories are managed (spec 0011, requirement 9). The card is a
 * link to Giderler only — no category create, rename or delete control exists in Ayarlar.
 */
export function CategoriesCard() {
  return (
    <section className="card" aria-labelledby="categories-heading">
      <h2 className="ch" id="categories-heading">
        Gider kategorileri
      </h2>
      <div className="catc">
        <div>
          <b>Kategoriler Giderler ekranında yönetilir</b>
          <p>Ekle, yeniden adlandır, sil — Giderler&apos;deki &quot;Kategorileri yönet&quot; ile.</p>
        </div>
        <a
          className="lnkb"
          href={ROUTES.expenses}
          onClick={(event) => {
            event.preventDefault();
            navigate(ROUTES.expenses);
          }}
        >
          Giderler&apos;e git →
        </a>
      </div>
    </section>
  );
}
