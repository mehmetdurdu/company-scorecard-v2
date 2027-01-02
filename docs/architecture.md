# Architecture

> Kaynak: brief §7–§10 ve bootstrap mülakatı (2026-12-20). Karar: ADR-0001.

## System overview

Şirket Karnesi tek deploy edilen bir **modüler monolittir**: .NET 10 backend (Clean Architecture +
CQRS), React SPA önyüz, PostgreSQL 18, Redis 8. Çok kiracılık **tek veritabanı + satır bazlı
izolasyon** ile sağlanır: her iş tablosu `tenant_id` taşır, EF Core global filtresi tenant bağlamı
olmadan sorguya izin vermez; tenant JWT claim'inden (ileride alt alan adından) çözülür. Hedef segment
(kurum başına ≤10 kullanıcı, ≤2.000 teklif/yıl) için mikroservis maliyeti gerekçesizdir; modül sınırları
mimari testlerle korunur (ADR-0001, `docs/decisions/0001-moduler-monolit-clean-architecture-cqrs.md`).

```
src/
  ScoreCard.Domain          zincir kuralları; hiçbir framework referansı yok
  ScoreCard.Application     CQRS komut/sorgu + pipeline behavior'ları
  ScoreCard.Infrastructure  EF Core/PostgreSQL, Redis, Identity, OTel, e-posta
  ScoreCard.PublicQuotes    token'lı anonim teklif görüntüleme/onay (ayrı modül)
  ScoreCard.Api             iç API host'u; PublicQuotes'u /public altında ayrı auth şemasıyla bağlar
web/                        React SPA (Vite)
tests/                      Domain.Tests · Application.Tests · Integration.Tests · Architecture.Tests
load/                       k6 senaryoları
```

**Pipeline (her komut/sorgu):** doğrulama → yetki (RBAC) → tenant bağlamı → telemetri → (yalnız
sorgularda) önbellek.

**Komutlar:** `OpenQuote`, `AddRevision`, `CloseQuote`, `RecordCollection`, `SaveTargets` (+ ilgili
dilimlerin komutları). **Sorgular:** `GetScorecard`, `GetPipeline`, `GetRevenuePlan`.

## Modules / components and ownership

Modüller Domain ve Application içinde dikey dilimlerdir (klasör = modül).

| Module | Single responsibility | Owns |
|---|---|---|
| Organization & Users | Kurum, kullanıcı, rol, kurum ayarları (para birimi, mali yıl, saat dilimi) | Organization, User |
| Customers | Hafif müşteri kartı | Customer |
| Quotes | Teklif yaşam döngüsü, revizyon zinciri, sonuçlandırma | Quote, QuoteRevision |
| Jobs & Revenue Plan | İş, dağıtım şablonu, gelir planı satırları, tahsilat | Job, RevenueLine |
| Expenses | Gider ve gider kategorileri; tekrar kuralı ve projeksiyon (v1, spec 0007: yalnız tek seferlik gider — tekrar kuralı ve projeksiyon ayrı spec, BR-14) | Expense, ExpenseCategory |
| Targets | Aylık hedef, sürüm tarihçesi, roll-up | Target |
| Scorecard | Karne hesapları — **yalnız sorgu, hiçbir şey yazmaz** | — (önbellek anahtarları) |
| Import | Excel'den müşteri, açık teklif, gider aktarımı | İçe aktarım oturumu |
| PublicQuotes | Token'lı public görüntüleme ve onay | PublicQuoteLink, onay kaydı |
| Notifications | Haftalık karne e-posta özeti | — |
| EventLog (çapraz) | Salt-ekleme olay günlüğü | EventLog |

## Communication rules

- Bir modül başka bir modülün handler'ını doğrudan çağırmaz.
- Modüller arası yazma, **aynı transaction içinde** dağıtılan in-process domain event'leriyle yapılır
  (ör. `QuoteWon` → iş açılışı). v1'de outbox yoktur; gerekirse ADR ile eklenir.
- Okuma, modülün Application katmanındaki sorgular üzerinden yapılır; Scorecard birden çok modülün
  verisini salt okur.
- Tahsilat, gider veya hedef yazan her komut ilgili dönemin karne önbellek anahtarlarını düşürür.
  Teklif hattı önbelleklenmez. Karne önbelleği karne dilimiyle gelir; o güne kadar tahsilat komutlarının
  (spec 0005: tahsil et, geri al) düşüreceği anahtar yoktur — bağlantıyı karne dilimi kurar. Spec 0006 karnenin
  hedef ve geciken kartlarını doldurdu ama önbelleği getirmedi: karne her açılışta iki ek toplu sorguyla
  (gerçekleşen, geciken) hesaplanır; `SaveTargets` de düşüreceği anahtar olmadan yazar (backlog B-34).
  Spec 0007 de önbellek getirmedi: gider komutları düşüreceği anahtar olmadan yazar; karne bu ayın gelir − gider
  kartını ve gider dağılımını her açılışta `(tenant_id, date)` indeksli toplu sorguyla hesaplar (B-34).
- Frontend yalnız `ScoreCard.Api` (iç) ve `/public` (PublicQuotes) uçlarıyla konuşur.

## Forbidden dependencies (make them testable)

`tests/Architecture.Tests` (NetArchTest) her kuralı assert eder; `scripts/check`'in parçasıdır.

- **AD-1:** `ScoreCard.Domain` hiçbir projeye ve framework'e referans vermez (EF Core, ASP.NET Core,
  Mediator, FluentValidation dahil).
- **AD-2:** `ScoreCard.Application`, Infrastructure, Api ve PublicQuotes'a referans vermez. İstisna:
  `IAppDbContext` üzerinden EF Core soyutlaması (tenant filtresi tek yerde, DbContext'te kalır).
- **AD-3:** `ScoreCard.PublicQuotes` Identity/JWT tiplerine ve iç API uçlarına erişmez; teklif modülüne
  yalnız dar arayüzle (`GetQuoteForToken`, `ApproveQuoteViaToken`) erişir.
- **AD-4:** Kiracıya ait her varlık `ITenantOwned` uygular; bunların hepsinde global query filter vardır.
- **AD-5:** Ham SQL yalnız Infrastructure'da yazılır ve her biri tenant parametresi taşır.
- **AD-6:** Frontend kalıcı yazılacak para hesabı yapmaz; toplamlar ve dağıtım API'den gelir. Gelir planı
  editörü bu yüzden yazmasız bir önizleme ucuna (`POST /api/jobs/{id}/revenue-plan/preview`) sorar: şablonun
  satırları, satırların toplamı, sözleşme tutarından farkı ve satır hataları oradan gelir (spec 0004).

## Gözlemlenebilirlik ve performans

- OpenTelemetry .NET SDK → OTLP → Grafana (Tempo, Prometheus, Loki); yerelde Docker Compose.
- İzler: komut/sorgu süreleri, önbellek isabeti, dış çağrılar. Metrikler: tenant bazlı trafik, hata
  oranı, geciken tahsilat hesap süresi, public uç 429 oranı.
- Redis önbellek anahtarı: `t:{tenantId}:{bölge}:{dönem}` — tek yardımcıdan üretilir.
- Hedefler: karne p95 < 800 ms (önbellekli) / < 2 sn (soğuk); k6 ay sonu senaryosu ve public uçta 429.

## Deliberately out of scope

Mikroservisler, mesaj kuyruğu, outbox, dış API, çoklu para birimi, on-prem kurulum, SSO (v2),
muhasebe entegrasyonu (v2), teklif PDF'i (v2), alt alan adıyla tenant çözümleme (skeleton JWT claim'i
ile başlar).
