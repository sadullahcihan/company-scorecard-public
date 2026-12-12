/** Turkish month names, index 0 = month 1 (Ocak); the API sends the month as 1..12. */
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

export function monthName(month: number): string {
  return MONTH_NAMES[month - 1] ?? '';
}

/** The fixed facts shown read-only on the form (spec 0011, requirement 4). */
export const TIME_ZONE_TEXT = 'Europe/Istanbul (UTC+03:00)';
export const CURRENCY_TEXT = 'Türk lirası (TRY)';

/** The page subtitle under h1 "Ayarlar" (mockup `head()`), shown in the ready, loading and load-error states. */
export const PAGE_SUBTITLE = 'Kurum bilgileri, kullanıcılar ve gider kategorileri · Yalnız Kurum Sahibi görür';
