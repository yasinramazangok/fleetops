// All user-facing text, in Turkish. Identifiers stay English.

export const strings = {
  appName: 'FleetOps',
  common: {
    retry: 'Tekrar dene',
    unexpectedError: 'Beklenmeyen bir hata oluştu. Lütfen tekrar deneyin.',
    missingApiUrl: 'EXPO_PUBLIC_API_URL tanımlı değil. mobile/.env.example dosyasını mobile/.env olarak kopyalayıp Expo’yu yeniden başlatın.',
    backendUnreachable: (url: string) => `Sunucuya ulaşılamıyor: ${url}`,
    backendLine: (url: string) => `Sunucu: ${url}`,
  },
  signIn: {
    subtitle: 'İHA Filo Yönetimi',
    email: 'E-posta',
    password: 'Şifre',
    submit: 'Giriş yap',
    submitting: 'Giriş yapılıyor…',
    invalidCredentials: 'E-posta veya şifre hatalı.',
    emailInvalid: 'Geçerli bir e-posta adresi girin.',
    passwordInvalid: 'Şifrenizi girin.',
  },
  drones: {
    title: 'Filo',
    signOut: 'Çıkış',
    userLine: (displayName: string, role: string) => `${displayName} · ${role}`,
    counterTotal: 'Toplam',
    counterAirborne: 'Havada',
    counterConnectivityIssue: 'Bağlantı sorunu',
    empty: 'Size atanmış drone yok.',
    loadFailed: 'Drone listesi yüklenemedi.',
    noData: 'Henüz veri yok',
    serialAndModel: (serial: string, model: string) => `Seri no: ${serial} · Model: ${model}`,
    altitudeAndSpeed: (altitudeM: number, speedMps: number) => `${altitudeM} m · ${speedMps} m/s`,
    battery: 'Batarya',
  },
  timeAgo: {
    seconds: (n: number) => `${n} sn önce`,
    minutes: (n: number) => `${n} dk önce`,
    hours: (n: number) => `${n} sa önce`,
    days: (n: number) => `${n} gün önce`,
  },
  labels: {
    operational: {
      Idle: 'İstasyonda',
      TakingOff: 'Kalkıyor',
      InFlight: 'Uçuşta',
      Returning: 'Dönüyor',
      Landing: 'İniyor',
    },
    connectivity: {
      Online: 'Bağlı',
      Stale: 'Zayıf bağlantı',
      Offline: 'Bağlantı yok',
    },
    role: {
      Admin: 'Yönetici',
      Operator: 'Operatör',
    },
  },
} as const;
