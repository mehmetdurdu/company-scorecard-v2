# Conventions

> Bootstrap mülakatından (2026-12-20). Her kural ya araçla zorlanır ya da review'da kontrol edilir.

## Language
- Chat language (interviews, sessions): Türkçe (`tr`)
- Document language (docs/, specs, plans, ADRs, review and verify reports): Türkçe (`tr`)
- Always English (protocol, not prose): ANEW core files, template headings and field labels,
  `Status:` values (Draft / Approved / In progress / Shipped), `Approved by / on:`, `Source:`.
- Code identifiers, branch names, commit messages: **İngilizce**. `docs/domain.md` TR → EN eşlemesi
  bağlayıcıdır. Arayüz metinleri Türkçe, kaynak dosyasında (v1 tek dil).
- Agent messages (handoff summaries, refusals, `Next:` lines): chat language; command names, file
  paths and protocol fields verbatim.

## Language & framework versions
- .NET 10 (LTS), C# 14 — SDK `global.json` ile sabit; NuGet sürümleri `Directory.Packages.props`
  (Central Package Management) + lock dosyası.
- ASP.NET Core Minimal API · EF Core 10 + Npgsql · Mediator (martinothamar, source generator) ·
  FluentValidation · ASP.NET Core Identity + JWT · OpenTelemetry .NET SDK.
- React 19 · TypeScript 5 (strict) · Vite · TanStack Query · React Router · Node 24 LTS · pnpm
  (`packageManager` alanı ile sabit) · `pnpm-lock.yaml`.
- PostgreSQL 18 · Redis 8 · k6 — **Docker konteynerinde** (yerel kurulum yok).
- Kesin sürümler (spec 0001): .NET SDK 10.0.401 · EF Core / ASP.NET 10.0.16 · Npgsql EF 10.0.4 · Mediator 3.0.2 ·
  FluentValidation 12.2.0 · xUnit v3 4.0.4 (Microsoft.Testing.Platform) · Testcontainers 4.17.0 · React 19.3 ·
  React Router 7.18 · TanStack Query 5.108 · Vite 8.4 · Vitest 5.1 · TypeScript 5.9 · pnpm 10.34. Tam liste:
  `Directory.Packages.props` ve `web/package.json` + lock dosyaları (tek kaynak onlardır).

## Naming
- .NET standart kuralları; dosya başına tek tip; namespace = klasör.
- Komut/sorgu: fiil + nesne (`OpenQuote`, `GetScorecard`); handler `<Ad>Handler`.
- Testler: `Metot_Durum_Beklenen` (ör. `Allocate_ThreeInstallments_RemainderOnLast`).
- Veritabanı: snake_case tablo/kolon (`EFCore.NamingConventions`).
- React: bileşen `PascalCase.tsx`, hook `useX.ts`, test `*.test.tsx` yanında.
- İnsan okunur kimlikler: `TKF-YYYY-NNN`, `İŞ-NNN` (kodda/URL'de `IS-NNN`).

## Error handling
- Beklenen hatalar (doğrulama, bulunamadı, iş kuralı, yetki) **Result** tipiyle döner; exception yalnız
  beklenmeyen durum içindir.
- API hataları RFC 9457 **ProblemDetails**: 400 doğrulama (alan hatalarıyla) · 401 kimliksiz · 404
  yok **veya başka kiracının** (403 değil — varlık sızdırılmaz) · 409 eşzamanlılık çakışması · 422 iş
  kuralı ihlali · 429 limit aşımı (`Retry-After`).
- Stack trace, SQL, iç tip adları ve tenant bilgisi istemciye hiçbir zaman gitmez.

## Data rules
- **Para:** C# `decimal` + `Money` value object; PostgreSQL `numeric(18,2)`; API'de JSON **string**
  (`"1840000.00"`). `float`/`double` para için yasaktır. Gösterim tr-TR, bin ayracı, varsayılan kuruşsuz.
- **Yuvarlama:** `MidpointRounding.AwayFromZero` genel kuraldır. İstisna, N eşit taksit: her taksit kuruşa
  aşağı kesilir, kalan fark son taksite eklenir (₺775.000 / 6 → 5 × ₺129.166,66 + ₺129.166,70; spec 0004,
  G1). Satır toplamı = sözleşme tutarı (BR-9, testle korunur).
- **Dönem:** `Period` value object, `YYYY-MM`.
- **Zaman:** iş tarihleri `DateOnly` (`date`); olay anları `DateTimeOffset` UTC (`timestamptz`).
  "Bugün" ve GECİKTİ kurum saat dilimine göre (varsayılan `Europe/Istanbul`). Saat yalnız `TimeProvider`
  üzerinden; `DateTime.Now`/`UtcNow` yasak.
- **Kimlikler:** birincil anahtar UUID v7 (`Guid.CreateVersion7`); insan okunur numara kiracı başına
  sıralı, `(tenant_id, number)` benzersiz.
- **Tenant:** kiracıya ait her tablo `tenant_id` taşır; varlık `ITenantOwned` uygular (AD-4).

## Known traps
- Türkçe kültürde `ToUpper`/`ToLower` İ/ı'yı bozar — kodda `ToUpperInvariant` / `StringComparison.Ordinal` kullan — from bootstrap 2026-12-20.
- `IgnoreQueryFilters()` ve ham SQL tenant filtresini atlar — yalnız ADR'li yerlerde; ham SQL her zaman tenant parametresi taşır (AD-5) — from bootstrap 2026-12-20.
- EF Core query filter tenant değerini model kurulurken sabitleyebilir — filtre DbContext örneğinin `TenantId` özelliğine başvurur — from bootstrap 2026-12-20.
- Tenant'sız Redis anahtarı kiracılar arası sızıntıdır — anahtar yalnız tek yardımcıdan, `t:{tenantId}:…` — from bootstrap 2026-12-20.
- System.Text.Json `decimal`'ı JSON number yazar, JS'te float'a düşer — para için global string converter — from bootstrap 2026-12-20.
- Vite `VITE_` değişkenleri istemci paketine gömülür — oraya asla secret konmaz — from bootstrap 2026-12-20.
- Excel'de `=`, `+`, `-`, `@` ile başlayan hücre formül enjeksiyonudur — içe aktarımda reddet/metin olarak etiketle; dışa aktarımda `'` öneki — from bootstrap 2026-12-20.
- EF Core: domain'de anahtarı verilen yeni çocuk varlık, anahtar "üretilen" işaretliyse var sayılıp UPDATE edilir → `DbUpdateConcurrencyException` — domain'de üretilen kimliklere `ValueGeneratedNever()` — from spec 0002 review 2026-12-21.
- EF Core `Database.SqlQuery<T>` composable sayılır; `INSERT … RETURNING` gibi composable olmayan SQL'de `Single`/`First`/`Any` sorguyu alt sorguya sarar ve bozar — önce `ToListAsync()` ile materyalize et — from spec 0002 review 2026-12-21.

- Gider kategorisi ad anahtarı (`ExpenseCategory.NameKey`) **bilerek** `tr-TR` `TextInfo.ToUpper`'dır ("kira" = "KİRA", "ı" ≠ "i"): kullanıcının gördüğü Türkçe adın benzersizliği; tek kaynak `CategoryRules.Key`. Başka her yerde yukarıdaki invariant/ordinal kuralı sürer. Sunucuda ICU gerekir — `InvariantGlobalization` `false` kalır (`Directory.Build.props`); alpine imajında `icu-libs` — from spec 0007 plan R4 2026-12-28.
- Aynı milisaniyedeki olayların sırası Guid v7 ile belirlenmez (zaman kısmı aynı, gerisi rastgele) — tarihçe `OccurredAt` azalan, eşitlikte `Id` azalan sıralanır; sırayı sınayan test kayıtlar arasında saati ilerletir (`Fixture.Clock.Advance`) — from spec 0006 plan check round 2, L-1 (A-1) 2026-12-27.
- TanStack Query v5: anahtarı değişen sorguda önbellek yoksa `isPending` yeniden true olur; `isPending` ile sayfayı iskelete çeviren ekranda filtre ya da dönem değişimi odağı düşürür — sayfa içi filtrede `placeholderData: keepPreviousData` (useJobs, usePipeline emsali). `keepPreviousData` ile filtre ve dönem kontrolleri `data`'dan değil istenen state'ten çizilir — from spec 0007 review round 1, M-1 (A-9) 2026-12-29; review round 2, L-1 (A-10) 2026-12-29.

## Enforced by tooling
<!-- Walking skeleton bunları check.conf'a bağlar; o zamana kadar plan. -->
- `Nullable` enable, `TreatWarningsAsErrors`, .NET analyzer'ları (`AnalysisLevel` latest-recommended).
- `dotnet format --verify-no-changes`.
- Mimari kurallar AD-1…AD-6 → `tests/Architecture.Tests` (NetArchTest).
- `tsc --noEmit` (strict), ESLint, Prettier `--check`.
- Bağımlılık açıkları: `dotnet list package --vulnerable --include-transitive`, `pnpm audit --audit-level high`.
