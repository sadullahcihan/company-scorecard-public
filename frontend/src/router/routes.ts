export const ROUTES = {
  login: '/giris',
  karne: '/karne',
  quotes: '/teklifler',
  jobs: '/isler',
  expenses: '/giderler',
  targets: '/hedefler',
  settings: '/ayarlar',
  account: '/hesabim',
  setPassword: '/sifre-belirle',
} as const;

export type AppPath = (typeof ROUTES)[keyof typeof ROUTES];
