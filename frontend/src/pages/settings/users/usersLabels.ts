import { ApiError } from '../../../api/client';

/** The four roles in the order the role choice draws them, each with its one-line description (spec 0012, User experience; mockup texts). */
export const ROLE_CHOICES = [
  { value: 'Owner', label: 'Kurum Sahibi', description: 'Her şey: hedefler, ayarlar, kullanıcılar.' },
  { value: 'Sales', label: 'Satış', description: 'Müşteriler ve teklifler; yalnız kendi işlerini görür.' },
  { value: 'Finance', label: 'Finans', description: 'İşler, faturalar, tahsilatlar ve giderler.' },
  { value: 'Viewer', label: 'Görüntüleyici', description: 'Yalnız okur; hiçbir şeyi değiştiremez.' },
] as const;

export const NAME_MAX = 100;
export const EMAIL_MAX = 320;
export const PASSWORD_MIN = 10;
export const PASSWORD_MAX = 128;

export const MESSAGES = {
  nameRequired: 'Ad soyad boş olamaz.',
  nameTooLong: 'Ad soyad en çok 100 karakter olabilir.',
  emailInvalid: 'Geçerli bir e-posta adresi yaz.',
  emailTooLong: 'E-posta en çok 320 karakter olabilir.',
  roleRequired: 'Bir rol seç.',
  passwordTooShort: 'Şifre en az 10 karakter olmalı.',
  passwordTooLong: 'Şifre en çok 128 karakter olabilir.',
  saveFailed: 'Kaydedilemedi.',
  // After "Kaydedilemedi." (mockup tab 13 draws the add dialog; the other dialogs say what did not change in the same pattern).
  saveFailedAdd: 'Bir sorun oluştu, kullanıcı eklenmedi. Yazdıkların burada duruyor; yeniden dene.',
  saveFailedRole: 'Bir sorun oluştu, rol değişmedi. Seçimin burada duruyor; yeniden dene.',
  saveFailedDeactivate: 'Bir sorun oluştu, kullanıcı pasife alınmadı. Yeniden dene.',
  saveFailedReset: 'Bir sorun oluştu, şifre değişmedi. Yazdığın şifre burada duruyor; yeniden dene.',
  saveFailedReactivate: 'Bir sorun oluştu, kullanıcı yeniden etkinleştirilmedi. Yeniden dene.',
  conflict: 'bu arada değişti.',
  conflictHelp: 'Başka bir kurum sahibi bu kullanıcıyı senden önce güncelledi. Hiçbir şey kaydedilmedi.',
  lastOwner: 'Kurumda en az bir etkin kurum sahibi kalmalı.',
  lastOwnerHelp: 'Önce başka bir kullanıcıyı kurum sahibi yap.',
  nothingChanged: 'Hiçbir şey değişmedi.',
  eventLogged: 'Değişiklik olay kaydına yazıldı.',
} as const;

/** The add dialog's intro line and field hints (mockup tab 3; spec 0017, requirement 8 changed the intro and the password hint). */
export const ADD_TEXTS = {
  intro: 'Kullanıcı bu kuruma eklenir. İlk girişinde verdiğin şifreyi kendi şifresiyle değiştirmesi istenir.',
  nameHint: 'En çok 100 karakter.',
  emailHint: 'Giriş bu adresle yapılır; harfler yazıldığı gibi saklanır.',
  passwordHint:
    'En az 10, en çok 128 karakter. Şifreyi kullanıcıya güvenli bir yoldan ilet; kullanıcı ilk girişte değiştirecek.',
} as const;

/** The role dialog's line under the title (mockup tabs 8 and 11): one's own role ends one's session. */
export const ROLE_TEXTS = {
  title: (name: string) => `Rolü değiştir — ${name}`,
  selfLead: 'Kendi rolünü değiştiriyorsun: kaydedince oturumun kapanır, yeni rolünle yeniden giriş yaparsın.',
  otherLead:
    'Açık oturumu kapanır; yeniden girişte yeni rolüyle devam eder. Sorumlu olduğu teklif ve işler olduğu gibi kalır.',
  current: ' · şu anki',
} as const;

/** The deactivate and reactivate confirmations (mockup tabs 9 and 10): a question as the title and what follows as a list. */
export const STATUS_TEXTS = {
  deactivateTitle: (name: string) => `${name} pasife alınsın mı?`,
  deactivatePoints: [
    'Açık oturumu hemen kapanır, giriş yapamaz.',
    'Sorumlu olduğu teklif ve işler olduğu gibi kalır; yeni tekliflerde sorumlu olarak seçilemez.',
    'Hesabı silinmez; istediğin zaman yeniden etkinleştirebilirsin.',
  ],
  reactivateTitle: (name: string) => `${name} yeniden etkinleştirilsin mi?`,
  reactivatePoints: (roleLabel: string) => [
    `${roleLabel} rolüyle geri gelir.`,
    'Eski şifresiyle hemen giriş yapabilir; şifre değişmez.',
  ],
} as const;

/** The line between an addition's banner title and "Değişiklik olay kaydına yazıldı." (mockup tab 7; spec 0017, requirement 8). */
export const addedLead = (roleLabel: string) => `${roleLabel} rolüyle; ilk girişinde verdiğin şifreyi değiştirecek.`;

/** The reset dialog (spec 0019, requirement 2; mockup tab 3). */
export const RESET_TEXTS = {
  title: (name: string) => `Şifreyi sıfırla — ${name}`,
  subtitle: 'Kullanıcıya yeni bir geçici şifre verirsin; ilk girişinde onu kendi şifresiyle değiştirmesi istenir.',
  points: [
    'Eski şifresi artık giriş yapmaz; açık oturumları hemen kapanır.',
    'Çok fazla hatalı deneme yüzünden giriş kilitliyse kilit kalkar.',
    'Rolü, durumu, teklif ve işleri değişmez.',
  ],
  label: 'Geçici şifre',
  hint: 'En az 10, en çok 128 karakter. Şifreyi kullanıcıya güvenli bir yoldan ilet; ilk girişte değiştirecek.',
  submit: 'Şifreyi sıfırla',
  submitting: 'Sıfırlanıyor…',
  bannerLead: 'Açık oturumları kapandı; ilk girişinde kendi şifresini belirleyecek.',
} as const;

/** Banner titles of a successful write (spec 0012, requirement 10). */
export const bannerTitle = {
  added: (name: string) => `${name} eklendi.`,
  role: (name: string, roleLabel: string) => `${name} artık ${roleLabel}.`,
  deactivated: (name: string) => `${name} pasife alındı.`,
  reactivated: (name: string) => `${name} yeniden etkinleştirildi.`,
  reset: (name: string) => `${name} için geçici şifre belirlendi.`,
} as const;

/** What a dialog shows after a failed write: a conflict (the list moved on), a refusal with its own text, or a plain failure. */
export type WriteFailure =
  { readonly kind: 'conflict' } | { readonly kind: 'refused'; readonly message: string } | { readonly kind: 'failed' };

/**
 * 409 → conflict; 400 with a message (the last-Owner or deactivated-user refusal) → that message; anything else, a network
 * failure included → a plain "Kaydedilemedi." without technical detail.
 */
export function toWriteFailure(error: unknown): WriteFailure {
  if (error instanceof ApiError) {
    if (error.status === 409) return { kind: 'conflict' };
    if (error.status === 400 && error.detail !== null && Object.keys(error.fieldErrors).length === 0) {
      return { kind: 'refused', message: error.detail };
    }
  }
  return { kind: 'failed' };
}
