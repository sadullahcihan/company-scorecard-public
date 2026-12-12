import { MISSING } from '../../ui/format';

// Display only: names and formats of what the API sends (spec 0016, requirement 12). Nothing here adds, divides or counts,
// except the edit form's labelled typing aid ("Girilen toplam … · kaydedilmedi"), which lives in TargetEditForm.

export const MONTH_NAMES = [
  'Ocak',
  'Şubat',
  'Mart',
  'Nisan',
  'Mayıs',
  'Haziran',
  'Temmuz',
  'Ağustos',
  'Eylül',
  'Ekim',
  'Kasım',
  'Aralık',
] as const;

export const MONTH_SHORT = [
  'Oca',
  'Şub',
  'Mar',
  'Nis',
  'May',
  'Haz',
  'Tem',
  'Ağu',
  'Eyl',
  'Eki',
  'Kas',
  'Ara',
] as const;

export const monthName = (month: number): string => MONTH_NAMES[month - 1] ?? String(month);

/** "Kasım, Aralık" — the months of a save, in calendar order as the server sent them. */
export const monthList = (months: readonly number[]): string => months.map(monthName).join(', ');

export const pageSubtitle = (year: number) =>
  `Tahsil edilen gelir hedefi · aylık · ${year} takvim yılı · Tüm tutarlar KDV hariç`;
export const SUBTITLE_NO_YEAR = 'Tahsil edilen gelir hedefi · aylık · Tüm tutarlar KDV hariç';

export const READ_ONLY_LINE = 'Hedefleri yalnız kurum sahibi değiştirir.';
export const NO_PERMISSION_TEXT = 'Hedefler kurum sahibi, finans ve görüntüleyiciye açık.';
export const FEED_TITLE = 'Hedef beslemesi.';
export const FEED_TEXT =
  'Tahsil edilen elle girilmez: iptal edilmemiş tahsilatların tahsilat tarihine göre aylık toplamıdır (Karne’deki "Tahsil edilen" ile aynı). Çeyrek ve yıl hedefi ayların toplamıdır.';
export const EDIT_HINT =
  'Tam lira, kuruşsuz (örnek 250.000). Boş bırakılan ay hedefsiz sayılır; ₺0 geçerli bir hedeftir. Geçmiş aylar da değiştirilebilir; her değişiklik geçmişe yazılır.';
export const HISTORY_FOOT = 'Her kayıt olay kaydına yazılır; geçmiş silinmez ve değiştirilemez.';

const CURRENCY = '₺';
const MINUS = '−';
const whole = new Intl.NumberFormat('tr-TR', { maximumFractionDigits: 0, useGrouping: true });
const withKurus = new Intl.NumberFormat('tr-TR', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
  useGrouping: true,
});

/** `₺180.000`, `₺400.000,50`: whole liras, kuruş only when the amount has them (actuals keep kuruş, requirement 12). */
export function formatTableMoney(value: number | null | undefined): string {
  if (value === null || value === undefined || !Number.isFinite(value)) return MISSING;
  const cents = Math.round(Math.abs(value) * 100);
  const sign = value < 0 && cents > 0 ? MINUS : '';
  const text = cents % 100 === 0 ? whole.format(cents / 100) : withKurus.format(cents / 100);
  return `${sign}${CURRENCY}${text}`;
}

/** A difference with its sign: `+₺10.000`, `−₺30.000` (ink, never red), `₺0`, `—`. */
export function formatDifference(value: number | null | undefined): { sign: '+' | '−' | ''; text: string } {
  if (value === null || value === undefined || !Number.isFinite(value)) return { sign: '', text: MISSING };
  const text = formatTableMoney(Math.abs(value));
  if (Math.round(value * 100) === 0) return { sign: '', text };
  return value < 0 ? { sign: MINUS, text } : { sign: '+', text };
}

/** `%76`, `—`: the server's whole percent as given. */
export const formatPercent = (value: number | null | undefined): string =>
  value === null || value === undefined ? MISSING : `%${value}`;

/** A typed amount shown back in a field: `250.000`. */
export const formatAmountInput = (amount: number): string => whole.format(amount);
