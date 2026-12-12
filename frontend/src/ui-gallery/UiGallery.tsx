// Development-only gallery of the UI kit at /_ui (spec 0007, Requirement 10). App.tsx loads it only
// when import.meta.env.DEV is true; scripts/assert-prod-bundle.mjs proves it is absent from dist/.
import { useId, useState, useSyncExternalStore, type MouseEvent, type ReactNode } from 'react';
import { BarChart } from '../ui/BarChart';
import { Callout } from '../ui/Callout';
import { ConfirmDialog } from '../ui/ConfirmDialog';
import { DataTable, type Column } from '../ui/DataTable';
import { Dialog } from '../ui/Dialog';
import { EmptyPanel } from '../ui/EmptyPanel';
import { ErrorPanel } from '../ui/ErrorPanel';
import { FilterBar } from '../ui/FilterBar';
import { FilterChip } from '../ui/FilterChip';
import { formatDate, formatDateTime, formatMoney, formatMoneyShort } from '../ui/format';
import { HeroCard, type HeroState } from '../ui/HeroCard';
import { InfoTag } from '../ui/InfoTag';
import { NoPermissionPanel } from '../ui/NoPermissionPanel';
import { NoteCard } from '../ui/NoteCard';
import { StatusPill } from '../ui/StatusPill';
import { STATUS_GROUPS } from '../ui/statusTokens';
import {
  FORMATTER_SAMPLES,
  SAMPLE_HEROES,
  SAMPLE_LABEL,
  SAMPLE_Q4,
  SAMPLE_QUOTES,
  SAMPLE_QUOTES_TOTAL,
  type FormatterSample,
  type SampleQuote,
} from './gallerySamples';

const noop = () => undefined;

// ---- hash state: #<component>/<state> ----
const HASH_EVENT = 'ui-gallery:hash';

function subscribeHash(onChange: () => void): () => void {
  window.addEventListener('hashchange', onChange);
  window.addEventListener(HASH_EVENT, onChange);
  return () => {
    window.removeEventListener('hashchange', onChange);
    window.removeEventListener(HASH_EVENT, onChange);
  };
}

const readHash = () => window.location.hash.replace(/^#/, '');

function go(event: MouseEvent<HTMLAnchorElement>, hash: string) {
  event.preventDefault();
  window.history.replaceState(null, '', `#${hash}`);
  window.dispatchEvent(new Event(HASH_EVENT));
}

// ---- state renderers ----
const QUOTE_COLUMNS: Column<SampleQuote>[] = [
  {
    key: 'title',
    header: 'Teklif',
    render: (q) => (
      <>
        <b>{q.title}</b>
        <div className="small">
          {q.id} · {q.revision}
        </div>
      </>
    ),
  },
  { key: 'customer', header: 'Müşteri', render: (q) => q.customer },
  { key: 'amount', header: 'Tutar', render: (q) => formatMoney(q.amount), amount: true },
  { key: 'status', header: 'Durum', render: (q) => <StatusPill status={q.status} /> },
  { key: 'age', header: 'Yaş', render: (q) => q.age },
];

function TableSample({ mode }: { mode: 'filled' | 'loading' | 'empty' }) {
  return (
    <DataTable<SampleQuote>
      caption="Örnek tablo"
      columns={QUOTE_COLUMNS}
      rows={mode === 'filled' ? SAMPLE_QUOTES : []}
      rowKey={(q) => q.id}
      rowLabel={(q) => q.title}
      defaultSelectedKey={SAMPLE_QUOTES[0]?.id ?? null}
      loading={mode === 'loading'}
      total={{ title: 'Toplam', amount: formatMoney(SAMPLE_QUOTES_TOTAL) }}
      empty={{
        title: 'Kayıt yok',
        message: 'Boş durum mesajı ve isteğe bağlı birincil işlem tablo içinde.',
        action: { label: '+ Yeni kayıt', onClick: noop },
      }}
    />
  );
}

function StatusSample() {
  return (
    <div className="card pad">
      {STATUS_GROUPS.map((group) => (
        <div key={group.title}>
          <div className="lbl">{group.title}</div>
          <p className="pill-row">
            {group.statuses.map((status) => (
              <StatusPill key={status} status={status} />
            ))}
          </p>
        </div>
      ))}
      <div className="lbl">Bilgi etiketi</div>
      <p className="pill-row">
        <InfoTag>süresi geçti</InfoTag>
      </p>
    </div>
  );
}

const STATUS_FILTER = [
  { value: 'open', label: 'Açık' },
  { value: 'closed', label: 'Kapanan' },
  { value: 'all', label: 'Tümü' },
];
const OWNER_FILTER = [
  { value: 'all', label: 'Tümü' },
  { value: 'me', label: 'Ben' },
];

function FilterSample({ open }: { open: boolean }) {
  const [search, setSearch] = useState('');
  return (
    <FilterBar
      search={open ? undefined : { label: 'Ara', value: search, onChange: setSearch }}
      action={{ label: '+ Yeni Teklif', onClick: noop }}
    >
      <FilterChip label="Durum" options={STATUS_FILTER} defaultValue="open" defaultOpen={open} />
      {!open && (
        <FilterChip
          label="Dönem"
          options={[
            { value: 'Q4', label: 'Q4' },
            { value: 'Q3', label: 'Q3' },
          ]}
          defaultValue="Q4"
        />
      )}
      <FilterChip label="Sorumlu" options={OWNER_FILTER} defaultValue="all" />
    </FilterBar>
  );
}

function HeroSample({ state }: { state: HeroState }) {
  const { target, pipeline, net, overdue } = SAMPLE_HEROES;
  return (
    <div className="grid4">
      <HeroCard
        dark
        state={state}
        label="Q4 hedefi → gerçekleşen"
        figure={formatMoneyShort(target.actual)}
        sub={`hedef ${formatMoneyShort(target.target)} · %${target.percent}`}
        progress={{ value: target.percent, label: 'Hedef gerçekleşme' }}
      />
      <HeroCard
        state={state}
        label="Açık teklif hattı"
        figure={formatMoneyShort(pipeline.amount)}
        sub={`${pipeline.openCount} açık teklif`}
      />
      <HeroCard
        state={state}
        label="Bu ay gelir − gider"
        figure={formatMoneyShort(net.amount)}
        sub={`gelir ${formatMoneyShort(net.revenue)} · gider ${formatMoneyShort(net.expense)}`}
      />
      <HeroCard
        state={state}
        alarm
        label="Geciken tahsilat"
        figure={formatMoneyShort(overdue.amount)}
        sub={`${overdue.lines} satır`}
      />
    </div>
  );
}

function ChartSample({ empty }: { empty: boolean }) {
  return (
    <BarChart
      title="Hedef vs gerçekleşen — Q4"
      months={empty ? [] : SAMPLE_Q4}
      footnote="Tahsil edilen gelir · KDV hariç"
      empty={{
        title: 'Bu dönem için veri yok',
        message: 'Hedef girildiğinde ve iş gelirleri tahsil edildikçe grafik dolar.',
      }}
    />
  );
}

function NotesSample() {
  return (
    <div className="narrow">
      <NoteCard title="Revizyon kuralı:">eski sürümler silinmez; teklif tek kayıt, sürümler zincir.</NoteCard>
      <Callout title="Kazanılınca ne olur?">
        Teklif işe dönüşür; sözleşme tutarı aylara dağıtılır ve hedef gerçekleşmesini beslemeye başlar.
      </Callout>
    </div>
  );
}

function FormDialogSample() {
  const id = useId();
  return (
    <Dialog
      open
      inline
      title="Yeni kayıt"
      onClose={noop}
      footer={
        <>
          <button className="btn btn-auto btn-sm btn-ghost" type="button">
            Vazgeç
          </button>
          <button className="btn btn-auto btn-sm" type="button">
            Kaydet
          </button>
        </>
      }
    >
      <div className="field">
        <label htmlFor={`${id}-title`}>Başlık</label>
        <input id={`${id}-title`} defaultValue="Sulama Otomasyonu" />
      </div>
      <div className="field">
        <label htmlFor={`${id}-amount`}>Tutar (₺, KDV hariç)</label>
        <input id={`${id}-amount`} defaultValue="0" aria-invalid="true" aria-describedby={`${id}-amount-error`} />
        <div className="field-error" id={`${id}-amount-error`}>
          Tutar sıfırdan büyük olmalı.
        </div>
      </div>
    </Dialog>
  );
}

function ButtonSamples() {
  return (
    <div className="card pad">
      <p className="pill-row">
        <button className="btn btn-auto btn-sm" type="button">
          Kaydet
        </button>
        <button className="btn btn-auto btn-sm" type="button" disabled aria-busy="true">
          Kaydediliyor
        </button>
        <button className="btn btn-auto btn-sm btn-ghost" type="button">
          Vazgeç
        </button>
        <button className="btn btn-auto btn-sm btn-ghost" type="button" disabled>
          Sil
        </button>
      </p>
      <p className="pill-row">
        <button className="btn btn-auto btn-sm" type="button" disabled>
          Planı kaydet
        </button>
        <button className="btn btn-auto btn-sm btn-danger" type="button">
          Pasife al
        </button>
        <button className="btn btn-auto btn-sm btn-danger" type="button" disabled>
          Pasife al (kullanılamaz)
        </button>
        <button className="btn btn-auto btn-sm btn-danger" type="button" disabled aria-busy="true">
          Pasife alınıyor
        </button>
      </p>
    </div>
  );
}

function formatted(sample: FormatterSample): string {
  switch (sample.kind) {
    case 'tam':
      return formatMoney(sample.input);
    case 'kısa':
      return formatMoneyShort(sample.input);
    case 'tarih':
      return formatDate(sample.input);
    default:
      return formatDateTime(sample.input);
  }
}

function FormatterSampleTable() {
  return (
    <div className="card table-card">
      <table className="data-table">
        <caption className="sr-only">Biçimleyici örnekleri</caption>
        <thead>
          <tr>
            <th scope="col">Girdi (API)</th>
            <th scope="col">Biçim</th>
            <th scope="col">Çıktı</th>
          </tr>
        </thead>
        <tbody>
          {FORMATTER_SAMPLES.map((sample, index) => (
            <tr key={index}>
              <td>
                <code>{String(sample.input)}</code>
              </td>
              <td>{sample.kind}</td>
              <td className="amt">{formatted(sample)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

// ---- the states of the approved mockup, plus "Düğmeler" (spec 0014) ----
type GalleryState = { slug: string; label: string; sub: string; render: () => ReactNode };
type GalleryComponent = { slug: string; title: string; states: GalleryState[] };

const COMPONENTS: GalleryComponent[] = [
  {
    slug: 'tablo',
    title: 'Tablo',
    states: [
      {
        slug: 'dolu',
        label: 'Dolu',
        sub: 'Büyük harfli küçük başlıklar; tutarlar kalın, tabular, sola hizalı; seçili satır açık mavi; toplam satırı tonlu.',
        render: () => <TableSample mode="filled" />,
      },
      {
        slug: 'yukleniyor',
        label: 'Yükleniyor',
        sub: 'İskelet satırlar; başlıklar hemen çizilir.',
        render: () => <TableSample mode="loading" />,
      },
      {
        slug: 'bos',
        label: 'Boş',
        sub: 'Kayıt yokken mesaj ve isteğe bağlı birincil işlem.',
        render: () => <TableSample mode="empty" />,
      },
    ],
  },
  {
    slug: 'durum-etiketi',
    title: 'Durum etiketi',
    states: [
      {
        slug: 'tumu',
        label: 'Tümü',
        sub: 'Renkler yalnız token tablosundaki anlamlarla; metin her zaman yazılı (renk tek başına anlam taşımaz).',
        render: () => <StatusSample />,
      },
    ],
  },
  {
    slug: 'filtre-cubugu',
    title: 'Filtre çubuğu',
    states: [
      {
        slug: 'varsayilan',
        label: 'Varsayılan',
        sub: 'Seçim çipleri solda, arama, birincil işlem sağda.',
        render: () => <FilterSample open={false} />,
      },
      {
        slug: 'acik-secim',
        label: 'Açık seçim',
        sub: 'Çip açıldığında seçenek listesi; ok tuşlarıyla gezinilir, Enter seçer, Esc kapatır.',
        render: () => <FilterSample open />,
      },
    ],
  },
  {
    slug: 'kahraman-kart',
    title: 'Kahraman kart',
    states: [
      {
        slug: 'dolu',
        label: 'Dolu',
        sub: 'Dört kart; ilki koyu, ilerleme çubuklu; geciken tutar kırmızı.',
        render: () => <HeroSample state="filled" />,
      },
      { slug: 'yukleniyor', label: 'Yükleniyor', sub: 'İskelet.', render: () => <HeroSample state="loading" /> },
      {
        slug: 'bos',
        label: 'Boş',
        sub: 'Veri yokken "—" ve "henüz veri yok".',
        render: () => <HeroSample state="empty" />,
      },
    ],
  },
  {
    slug: 'bar-grafik',
    title: 'Bar grafik',
    states: [
      {
        slug: 'dolu',
        label: 'Dolu',
        sub: 'Ay başına hedef (gri) ve gerçekleşen (mavi) çifti; açıklama sol altta, dipnot sağ altta.',
        render: () => <ChartSample empty={false} />,
      },
      { slug: 'bos', label: 'Boş', sub: 'Dönemde veri yokken.', render: () => <ChartSample empty /> },
    ],
  },
  {
    slug: 'not-kartlari',
    title: 'Not kartları',
    states: [
      {
        slug: 'not',
        label: 'Not ve olumlu açıklama',
        sub: 'Kural ve açıklamalar için beyaz not kartı; olumlu açıklama için yeşil çağrı kutusu.',
        render: () => <NotesSample />,
      },
    ],
  },
  {
    slug: 'durum-ekranlari',
    title: 'Durum ekranları',
    states: [
      {
        slug: 'hata',
        label: 'Hata',
        sub: 'Sade mesaj, teknik ayrıntı yok, "Yeniden dene".',
        render: () => <ErrorPanel onRetry={noop} />,
      },
      {
        slug: 'yetki-yok',
        label: 'Yetki yok',
        sub: 'Mesaj ve kullanıcının rolü.',
        render: () => <NoPermissionPanel role="Viewer" action={{ label: "Karne'ye dön", onClick: noop }} />,
      },
      {
        slug: 'bos',
        label: 'Boş',
        sub: 'Mesaj ve birincil işlem.',
        render: () => (
          <EmptyPanel title="Henüz kayıt yok" action={{ label: '+ Yeni kayıt', onClick: noop }}>
            İlk kaydını ekle.
          </EmptyPanel>
        ),
      },
    ],
  },
  {
    slug: 'diyalog',
    title: 'Diyalog',
    states: [
      {
        slug: 'form',
        label: 'Form',
        sub: 'Odak ilk alana gider, diyalog içinde kalır; Esc kapatır; kapanınca odak açan düğmeye döner.',
        render: () => <FormDialogSample />,
      },
      {
        slug: 'onay',
        label: 'Onay',
        sub: 'Geri alınamaz işlem için alertdialog; tehlikeli işlem kırmızı.',
        render: () => (
          <ConfirmDialog
            open
            inline
            title="Teklif kaybedildi olarak kapatılsın mı?"
            message="Kapanan teklif değiştirilemez."
            confirmLabel="Kapat"
            onConfirm={noop}
            onCancel={noop}
          />
        ),
      },
    ],
  },
  {
    slug: 'bicimleyiciler',
    title: 'Biçimleyiciler',
    states: [
      {
        slug: 'tutar-ve-tarih',
        label: 'Tutar ve tarih',
        sub: "Yalnız görüntüleme (tr-TR); hesap yapmaz, API'nin verdiği değeri biçimler.",
        render: () => <FormatterSampleTable />,
      },
    ],
  },
  {
    slug: 'dugmeler',
    title: 'Düğmeler',
    states: [
      {
        slug: 'durumlar',
        label: 'Durumlar',
        sub: 'Birincil, meşgul birincil (soluk mavi, bekleme imleci), devre dışı birincil ve tehlikeli (gri, izin yok imleci), ikincil ve devre dışı ikincil.',
        render: () => <ButtonSamples />,
      },
    ],
  },
];

function resolveHash(hash: string): { component: GalleryComponent; state: GalleryState } {
  const [componentSlug, stateSlug] = hash.split('/');
  const component = COMPONENTS.find((c) => c.slug === componentSlug) ?? COMPONENTS[0]!;
  const state = component.states.find((s) => s.slug === stateSlug) ?? component.states[0]!;
  return { component, state };
}

export default function UiGallery() {
  const hash = useSyncExternalStore(subscribeHash, readHash);
  const { component, state } = resolveHash(hash);
  const current = `${component.slug}/${state.slug}`;

  return (
    <div className="gal" data-ui-gallery="">
      <nav className="gnav" aria-label="UI kiti bileşenleri">
        <div className="brand">
          UI <b>KİTİ</b>
        </div>
        <p>/_ui · yalnız geliştirme</p>
        <p className="sample-label">{SAMPLE_LABEL}</p>
        {COMPONENTS.map((c) => {
          const target = `${c.slug}/${c.states[0]!.slug}`;
          const on = c === component;
          return (
            <a
              key={c.slug}
              href={`#${target}`}
              className={on ? 'on' : undefined}
              aria-current={on ? 'page' : undefined}
              onClick={(event) => go(event, target)}
            >
              {c.title}
            </a>
          );
        })}
      </nav>
      <main className="gal-main">
        <h1 className="page-title">{component.title}</h1>
        <p className="psub">{state.sub}</p>
        <nav className="strip" aria-label="Durumlar">
          {component.states.map((s) => {
            const target = `${component.slug}/${s.slug}`;
            const on = s === state;
            return (
              <a
                key={s.slug}
                href={`#${target}`}
                className={on ? 'on' : undefined}
                aria-current={on ? 'true' : undefined}
                onClick={(event) => go(event, target)}
              >
                {s.label}
              </a>
            );
          })}
        </nav>
        <div key={current} className="gal-stage">
          {state.render()}
        </div>
      </main>
    </div>
  );
}
