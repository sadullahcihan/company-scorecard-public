/** Texts of Hesabım and "Şifreni belirle" (spec 0017, requirements 1–7 and 18; mockup 1796989484-5454). */
export const ACCOUNT_TEXTS = {
  title: 'Hesabım',
  subtitle: 'Hesap bilgilerin ve şifren · Her rol kendi şifresini değiştirir',
  infoTitle: 'Hesap bilgileri',
  name: 'Ad soyad',
  email: 'E-posta',
  role: 'Rol',
  organization: 'Kurum',
  ownerChanges: 'Ad, e-posta ve rolü kurum sahibi değiştirir.',
  formTitle: 'Şifre değiştir',
  current: 'Mevcut şifre',
  sessionsNote: 'Şifreni değiştirince diğer cihaz ve sekmelerdeki oturumların kapanır; bu oturum açık kalır.',
  submit: 'Şifreyi değiştir',
} as const;

export const FORCED_TEXTS = {
  title: 'Şifreni belirle',
  lead: 'Kurum sahibinin verdiği şifreyle giriş yaptın. Devam etmek için onu kendi şifrenle değiştir.',
  current: 'Kurum sahibinin verdiği şifre',
  submit: 'Şifremi belirle',
  signOut: 'Çıkış yap',
} as const;

export const PASSWORD_TEXTS = {
  newPassword: 'Yeni şifre',
  newPasswordHint: 'En az 10, en çok 128 karakter. Birkaç kelimelik uzun bir cümle iyi bir şifredir.',
  repeat: 'Yeni şifre (tekrar)',
  show: 'Göster',
  saving: 'Kaydediliyor…',
} as const;

/** Banners: bold title, then the rest (mockup). */
export const BANNERS = {
  changed: {
    title: 'Şifren değiştirildi.',
    body: 'Diğer cihaz ve sekmelerdeki oturumların kapandı. Değişiklik olay kaydına yazıldı.',
  },
  locked: {
    title: 'Çok fazla hatalı deneme.',
    body: 'Şifre değişikliği ve bu e-posta adresiyle giriş 15 dakika kapalı. Bu oturum açık kalır; 15 dakika sonra yeniden dene.',
  },
  failed: { title: 'Kaydedilemedi.', body: 'Bir sorun oluştu, şifren değişmedi. Yeniden dene.' },
} as const;

/** The one-shot Karne banner after the forced change (requirement 7); the name is the first word of the user's name. */
export const welcomeBanner = (name: string) => ({
  title: 'Şifren belirlendi.',
  body: `Hoş geldin, ${name.trim().split(/\s+/)[0] ?? name}. Bundan sonra kendi şifrenle giriş yaparsın.`,
});
