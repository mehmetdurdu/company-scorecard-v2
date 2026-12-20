# ADR 0001 — Modüler monolit + Clean Architecture + CQRS, tek veritabanında satır bazlı tenant izolasyonu

- Status: Accepted
- Date: 2026-12-20

## Context
Şirket Karnesi, 5–100 kişilik KOBİ'lere çok kiracılı SaaS olarak sunulacak. v1 yükü küçük (kurum başına
≤10 kullanıcı, ≤2.000 teklif/yıl; karne < 2 sn), ama alan kuralları yoğun: revizyon salt-ekleme,
RevenueLine durum makinesi, hedef sürümleme, para değişmezleri. Kiracılar arası sızıntı en pahalı hata
türüdür. Brief (§8) .NET + Clean Architecture + CQRS, PostgreSQL ve tek veritabanı + satır bazlı
izolasyon öneriyor. Ekip küçük (tek geliştirici + AI). Bu karar bootstrap mülakatında alındı.

## Decision
Tek deploy edilen modüler monolit kuruyoruz: Domain / Application (CQRS, pipeline behavior'ları) /
Infrastructure / Api katmanları; public teklif onayı ayrı `ScoreCard.PublicQuotes` modülü. Tenancy tek
PostgreSQL veritabanında `tenant_id` + EF Core global query filter ile sağlanır; modül ve katman sınırları
NetArchTest mimari testleriyle (AD-1…AD-6) `scripts/check` içinde zorlanır.

## Consequences
- **Kazanç:** tek deploy, tek transaction ile zincir tutarlılığı (teklif kazanıldı → iş açıldı aynı
  transaction'da); domain framework'ten bağımsız ve hızlı test edilir; izolasyon tek yerde (DbContext).
- **Kazanç:** pipeline (doğrulama → RBAC → tenant → telemetri → önbellek) her komut/sorguda aynı sırayla
  çalışır; kursun teknik duraklarıyla bire bir hizalı.
- **Maliyet:** satır bazlı izolasyon tek bir filtre hatasına duyarlıdır → izolasyon regresyon paketi her
  endpoint için zorunlu (`docs/testing.md`), `IgnoreQueryFilters`/ham SQL kısıtlı (Known traps).
- **Maliyet:** modüller aynı süreçte; bir modülün yükü diğerlerini etkiler. Bağımsız ölçekleme yok.
- **Maliyet:** in-process domain event'leri outbox'sız; dış sistemlere güvenilir teslim gerektiğinde
  (v2 entegrasyonları) outbox eklenmeli.

## Alternatives considered
- **Mikroservisler:** bağımsız deploy ve ölçek sağlar; ama v1 yükünde gerekçesiz, dağıtık transaction ve
  operasyon maliyeti tek kişilik ekip için ağır. Kaybetti.
- **Kiracı başına veritabanı/şema:** izolasyonu güçlendirir; ama migration, bağlantı havuzu ve
  raporlama maliyeti yüzlerce küçük kiracıda büyür. Segment (KOBİ, düşük giriş fiyatı) için ağır. Kaybetti.
- **PostgreSQL Row-Level Security (RLS) tek başına:** veritabanı düzeyinde güçlü; ama bağlantı başına
  oturum değişkeni yönetimi ve EF Core ile test edilebilirlik zorlaşır. v1'de EF filtresi + regresyon
  paketi seçildi; RLS ikinci savunma hattı olarak yeniden değerlendirilebilir.
- **Katmansız, dikey dilim (vertical slice) mimarisi:** daha az tören; ama domain kurallarının framework'ten
  bağımsızlığı ve kursun Clean Architecture hedefi kaybolur. Kaybetti.

## Revisit triggers
- Bir kiracının yükü diğerlerini ölçülebilir biçimde etkiliyor (p95 hedefleri tenant bazında aşılıyor).
- Kurumsal paket kiracı başına fiziksel izolasyon talep ediyor.
- v2 entegrasyonları (Paraşüt/Logo) güvenilir dış teslim gerektiriyor → outbox ADR'si.
- Bir izolasyon açığı review veya üretimde yakalanıyor → RLS'i ikinci hat olarak ekle.
