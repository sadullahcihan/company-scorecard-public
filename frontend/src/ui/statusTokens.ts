// Status → pill text and tone (docs/design.md token table; spec 0007 mockup "Durum etiketi").
// The API sends English status names (BR-2, BR-6, BR-8); Turkish names exist only in the UI.

export type Tone = 'slate' | 'sky' | 'amber' | 'green' | 'red';

export const STATUS_TOKENS = {
  // Quote (BR-2)
  DRAFT: { label: 'TASLAK', tone: 'slate' },
  SENT: { label: 'GÖNDERİLDİ', tone: 'sky' },
  REVISED_SENT: { label: 'REVİZYONDA', tone: 'amber' },
  WON: { label: 'KAZANILDI', tone: 'green' },
  LOST: { label: 'KAYBEDİLDİ', tone: 'red' },
  ABANDONED: { label: 'VAZGEÇİLDİ', tone: 'slate' },
  // Revenue line (BR-8); OVERDUE is computed (PENDING with a past period), never stored.
  PENDING: { label: 'BEKLİYOR', tone: 'sky' },
  COLLECTED: { label: 'TAHSİL EDİLDİ', tone: 'green' },
  OVERDUE: { label: 'GECİKTİ', tone: 'red' },
  // Job (BR-6)
  ACTIVE: { label: 'AKTİF', tone: 'sky' },
  COMPLETED: { label: 'TAMAMLANDI', tone: 'green' },
  CANCELLED: { label: 'İPTAL', tone: 'slate' },
} as const satisfies Record<string, { label: string; tone: Tone }>;

export type StatusKey = keyof typeof STATUS_TOKENS;

export const STATUS_GROUPS: ReadonlyArray<{ title: string; statuses: readonly StatusKey[] }> = [
  { title: 'Teklif', statuses: ['DRAFT', 'SENT', 'REVISED_SENT', 'WON', 'LOST', 'ABANDONED'] },
  { title: 'Gelir planı satırı', statuses: ['PENDING', 'COLLECTED', 'OVERDUE'] },
  { title: 'İş', statuses: ['ACTIVE', 'COMPLETED', 'CANCELLED'] },
];
