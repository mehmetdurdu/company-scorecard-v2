# Security

> Bootstrap mülakatından (2026-12-20); brief §9 (OWASP eşlemesi, RBAC, rate limiting). Buradaki
> eşikler başlangıç varsayılanlarıdır: hepsi yapılandırmadan okunur, pilotla kalibre edilir.

## Secrets
- Secrets never enter the repo, specs, prompts, or chat. `.env` is gitignored; provide `.env.example`.
- Agents never print secret values, even when debugging.
- Yerelde `dotnet user-secrets` veya `.env`; ortam yapılandırmaları ayrıdır. Production yapılandırmasının
  güvenlik ayarlarını tarayan check adımı ilgili spec'te eklenir (A05).

## Input & output
- Sınırlarda FluentValidation (pipeline'ın ilk adımı); yalnız parametreli sorgular / EF Core (A03).
- Excel içe aktarım: yalnız `.xlsx`, ≤ 5 MB; içerik doğrulanır; `=`, `+`, `-`, `@` ile başlayan formül
  hücreleri reddedilir ve satır bazlı hata raporlanır.
- Production'da hata detayı kapalı; istemciye yalnız ProblemDetails (`docs/conventions.md`). Başka
  kiracının kaydı **404** döner (403 değil).
- Güvenlik başlıkları: CSP, HSTS, `X-Content-Type-Options: nosniff`, `frame-ancestors 'none'`,
  `Referrer-Policy: no-referrer` (public sayfada token sızmasın). CORS açık izin listesi. Her yerde TLS.
- **Loglama (A09):** EventLog salt eklenir; güvenlik olayları da yazılır (başarısız giriş, yetki ihlali
  denemesi, public uç anomalisi). Token, parola, JWT, refresh token ve public bağlantı URL'si **asla**
  loglanmaz.

## AuthN / AuthZ
- **Varsayılan reddet:** her endpoint bir yetki politikası ister; anonim uçlar yalnız `ScoreCard.PublicQuotes`
  modülünde ve kimlik doğrulama uçlarındadır (`POST /api/auth/login`, `POST /api/auth/refresh`); başka anonim
  uç yoktur — `EndpointSecurityTests` listeyi birebir doğrular. Çıkış kimlik ister.
- **Sıra (pipeline):** doğrulama → RBAC → tenant bağlamı. Tenant JWT claim'inden çözülür; tenant'sız
  sorgu çalışmaz (`docs/architecture.md`).
- **Kimlik (A02/A07):** ASP.NET Core Identity, varsayılan PBKDF2 hash; parola ≥ 10 karakter. Access JWT
  **15 dk**, bellekte. Refresh token **14 gün**, her kullanımda döner (rotating), `httpOnly; Secure;
  SameSite=Strict` cookie. Google/Microsoft OAuth. SSO v2.
- **Brute force:** hesap başına 15 dk'da 5 başarısız deneme → 15 dk kilit; IP başına dk'da 20 login.

**RBAC matrisi (v1)** — beklenen sonuç tablosu, testlerin kaynağı:

| Rol | Teklif | İş / Gelir | Gider | Hedef | Karne |
|---|---|---|---|---|---|
| Sahip | tümü | tümü | tümü | yaz | tümü |
| Satış | tümünü okur, kendi tekliflerini yazar | okuma | — | — | okuma |
| Finans | okuma | okuma; gelir planı yazar; tahsilat işler (tahsilat dilimi) | tümü | — | okuma |
| Görüntüleyici | — | — | — | — | okuma |

**Public teklif bağlantısı:**
- Token 256-bit, `RandomNumberGenerator` ile, URL-safe; veritabanında yalnız **SHA-256 hash'i** saklanır.
- Tek teklife bağlı; süre varsayılan **21 gün** (kurum ayarı); elle iptal edilebilir.
- Onay müşteriye gösterilen revizyona bağlanır (BR-15); değiştirilemez; görüntüleme ve onay IP + zaman
  damgasıyla EventLog'a yazılır.

**Rate limiting** (aşımda 429 + `Retry-After`):

| Yüzey | Limit |
|---|---|
| Public görüntüleme | IP başına 30/dk · token başına 10/dk |
| Public onay | token başına 5/dk |
| Login | IP başına 20/dk + hesap kilidi (yukarıda) |
| İç API | kullanıcı başına 300/dk |

## Dependencies
- **Onay:** yeni NuGet/npm bağımlılığı yalnız bir planın dosya listesinde, gerekçesiyle eklenir; plan
  onayı bağımlılık onayıdır. Plan dışı bağımlılık = sapma (R-07).
- **Lisans:** MIT, Apache-2.0, BSD, ISC serbest. GPL/AGPL, ticari veya source-available lisanslar ADR
  olmadan eklenmez (MediatR ve FluentAssertions'ın lisans değişikliği emsaldir).
- **Bakım:** son 12 ayda sürüm çıkmış, bakımcısı belli; terk edilmiş tek kişilik paket yok.
- **Açıklar:** check'te `dotnet list package --vulnerable --include-transitive` ve
  `pnpm audit --audit-level high`; High/Critical bulgu kırmızıdır (ağ gerektirir → full profil).
- **Sabitleme:** `Directory.Packages.props` + NuGet lock dosyası, `pnpm-lock.yaml`; lock dosyaları commit edilir.
- **Kripto:** kendi kripto/token kodunu yazma; .NET yerleşik API'leri (`RandomNumberGenerator`, Identity).

## Review lens
Security is a mandatory dimension of every independent review (see `prompts/review.md`), not a
separate afterthought phase.
