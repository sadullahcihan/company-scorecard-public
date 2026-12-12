import { CategoriesCard } from './CategoriesCard';
import { PAGE_SUBTITLE } from './settingsLabels';
import { UsersCard } from './UsersCard';
import './settings.css';

function noop() {}

/**
 * Ayarlar while `/api/me` or the profile loads (spec 0011, AC-11): heading, subtitle and category card drawn,
 * the form and the user list as titled skeleton cards in the page's two-column layout (mockup tab 1), announced.
 * The user list is the Kullanıcılar card's own loading state, "+ Kullanıcı ekle" drawn disabled (spec 0012, AC-15).
 */
export function SettingsSkeleton() {
  return (
    <div aria-busy="true">
      <span className="sr-only" role="status">
        Ayarlar yükleniyor
      </span>
      <h1 className="page-title">Ayarlar</h1>
      <p className="psub">{PAGE_SUBTITLE}</p>
      <div className="set-layout">
        <div className="set-col">
          <section className="card sec" aria-hidden="true">
            <div className="ch">Kurum bilgileri</div>
            <div className="body">
              {[1, 2, 3, 4].map((field) => (
                <div key={field}>
                  <div className="sk" style={{ width: '30%', height: 12, margin: '18px 0 8px' }} />
                  <div className="sk" style={{ height: 44, borderRadius: 10, margin: 0 }} />
                </div>
              ))}
            </div>
          </section>
          <CategoriesCard />
        </div>
        <UsersCard state={{ status: 'loading' }} onRetry={noop} onChanged={noop} onReload={noop} />
      </div>
    </div>
  );
}
