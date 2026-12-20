# Spec 0001 — Walking skeleton: tenant'lı giriş, boş karne, check adımlarının etkinleşmesi

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0001-plan.md`
- Self-critique: done

## Intent

Şirket Karnesi'nin ilk dilimi, ürünün iskeletini uçtan uca ayağa kaldırır: bir kurumun kullanıcısı
e-posta ve parolasıyla giriş yapar, yalnız kendi kurumunun bağlamında boş karne ekranını görür ve çıkış
yapar. Başarı: iki farklı kurumun kullanıcıları birbirinin hiçbir bilgisine erişemiyor; dört rolün
hepsi karneyi açabiliyor; `scripts/check` gerçek build, lint ve test adımlarıyla yerelde ve CI'da yeşil
ve bundan sonraki her dilim bu iskeletin üstüne kuruluyor. Bilinçli olarak yapılmayanlar: karne
hesapları (rakamlar sonraki dilimlerde), teklif/iş/gider/hedef ekranları, kurum kaydı (self-signup),
Google/Microsoft ile giriş, public uçlar, IP bazlı hız sınırı ve k6.

Netleştirme kararları (2026-12-20, MehmetDurdu25): yalnız e-posta + parola; kurum ve kullanıcılar
geliştirme seed'iyle oluşur; oturum modeli `docs/security.md`'deki haliyle (kısa erişim + dönen yenileme
+ hesap kilidi); boş karne Ekran 1'in düzeninde; menüde yalnız "Karne"; karne ve giriş telefonda
okunur; izolasyon kurum bilgisi üzerinden kanıtlanır ve regresyon paketi iskeleti kurulur; check.conf'un
k6 dışındaki adımlarının hepsi etkinleşir. Self-critique kararları (G1–G7, 2026-12-20,
MehmetDurdu25) ilgili gereksinimlere işlendi.

## Requirements

1. **Giriş.** Kullanıcı e-posta ve parolasıyla giriş yapar. Başarılı girişte kendi kurumunun karnesine
   ulaşır. Başarısız girişte hangi alanın hatalı olduğu söylenmez; kayıtlı olmayan bir e-posta da aynı
   yanıtı alır. Kayıtlı olmayan e-posta yanıt süresinden de ayırt edilemez: kayıtlı olmayan e-postada da parola doğrulaması kadar iş yapılır.
   E-posta karşılaştırması büyük/küçük harfe duyarsızdır ve kültürden bağımsız (invariant) normalize edilir (İ/ı).
2. **Hesap kilidi.** Aynı hesapta 15 dakika içinde 5 başarısız denemede hesap 15 dakika kilitlenir;
   kilitliyken doğru parola da reddedilir ve kilit mesajı gösterilir. Kilit süresi dolunca giriş
   yapılabilir. Başarılı giriş, başarısız deneme sayacını sıfırlar.
3. **Oturum.** Erişim yetkisi 15 dakika geçerlidir; süresi dolunca kullanıcı fark etmeden, 14 günlük
   yenileme süresi içinde yenilenir. Her yenileme kimliği tek kullanımlıktır.
   Daha önce kullanılmış bir yenileme kimliği tekrar gelirse o oturum ailesinin tamamı iptal edilir ve kullanıcı yeniden giriş yapar.
   Yenileme mümkün değilse kullanıcı "oturum süresi doldu" mesajıyla giriş ekranına döner.
4. **Çıkış.** Kullanıcı çıkış yapınca giriş ekranına döner ve o oturum bir daha kullanılamaz.
   Çıkış yalnız o cihazın oturumunu kapatır.
5. **Yetkisiz erişim.** Giriş yapmamış biri karneye gitmek isterse giriş ekranına yönlendirilir.
6. **Roller.** Sahip, satış, finans ve görüntüleyici rollerinin dördü de karneyi okuyabilir
   (`docs/security.md` RBAC matrisi). Karnede kullanıcının adı ve rolü görünür.
7. **Kiracı izolasyonu.** Her kullanıcı tek bir kuruma bağlıdır ve yalnız o kurumun bilgisini görür.
   Başka bir kurumun bilgisini isteyen kullanıcı "bulunamadı" yanıtı alır — o kurumun var olup olmadığı
   anlaşılmaz. Kimlik gerektiren her işlev bu kurala tabidir; sonradan eklenen işlevler de ek bir iş
   yapılmadan otomatik olarak izolasyon kontrolüne girer.
8. **Boş karne.** Karne, brief Ekran 1'in bilgi mimarisini taşır: başlık "Çeyreğin durumu" ve "Tüm
   tutarlar KDV hariç" notu; dört kahraman kart (Q4 hedefi → gerçekleşen, açık teklif hattı, bu ay
   gelir − gider, geciken tahsilat); aylık hedef vs gerçekleşme alanı; geciken tahsilatlar; gider
   dağılımı. Bu dilimde hepsi "Henüz veri yok" boş durumundadır. Üst çubukta dönem, kurum adı,
   kullanıcı adı, rolü ve çıkış bulunur.
   Dönem, kurumun saat diliminde bugünün takvim çeyreğidir (ör. "2026 Q4"); mali yıl başlangıcına göre çeyrek hedefler dilimiyle gelir.
9. **Telefon.** Karne ve giriş ekranı 360 px genişlikten itibaren yatay kaydırma olmadan okunur ve
   kullanılır.
10. **Demo verisi.** Bir geliştirme komutu iki demo kurum ve her birinde dört rolden birer kullanıcı
    oluşturur; tekrar çalıştırmak kayıtları çoğaltmaz; üretim ortamında çalışmaz.
    Demo kullanıcılarının parolası yerel geliştirme yapılandırmasından (user-secrets / .env) gelir; repoda yalnız `.env.example` içinde yer tutucu bulunur, gerçek parola asla commit edilmez.
11. **Mimari kurallar.** `docs/architecture.md` AD-1…AD-6 otomatik testlerle doğrulanır; bir ihlal
    `scripts/check`'i kırmızıya düşürür.
12. **Doğrulama sözleşmesi.** `scripts/check.conf`'taki planlı adımlar (k6 hariç) gerçek komutlarla
    etkinleşir; fast ve full profilleri yerelde ve CI'da çalışır; CI'a gerekli araç kurulumu eklenir.

## User experience

- **Flow:** Giriş ekranı → e-posta + parola → "Giriş yap" → karne (boş). Üst çubuktan "Çıkış" → giriş
  ekranı. Giriş yapmamışken karne adresi → giriş ekranı. Oturum yenilenemezse → giriş ekranı, S-8 mesajı.
- **States:**
  - S-1 Giriş ekranı (boş form) — artboard "1 · Giriş"
  - S-2 Boş karne: dört kart, grafik alanı, geciken tahsilatlar ve gider dağılımı "Henüz veri yok" —
    artboard "2 · Boş karne (masaüstü)" ve "3 · Boş karne (telefon)"
  - S-3 Karne yükleniyor (iskelet görünüm) — artboard "4 · Durumlar"
  - S-4 Karne yüklenemedi + "Tekrar dene" — artboard "4 · Durumlar"
  - S-5 Giriş gönderiliyor (düğme pasif, "Giriş yapılıyor…") — artboard "4 · Durumlar"
  - S-6 Hatalı e-posta veya parola — artboard "4 · Durumlar"
  - S-7 Hesap geçici olarak kilitli — artboard "4 · Durumlar"
  - S-8 Oturum süresi doldu — artboard "4 · Durumlar"
  - Yetkisiz durum: karnede yok (dört rolün hepsi okur); giriş yapmamış kullanıcı S-1'e yönlendirilir.
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/MqbzJvMxh2V4XqZZCf2o5c ,
  sabit sürüm `1797758428-2130` (2026-12-20, "spec 0001 mockup v1"). Kaynak: brief Ekran 1
  (`docs/brief/sirket-karnesi-domain-brief-v2.pdf`, s. 3). Mockup'ın sonraki sürümleri bu spec'i
  değiştirmez; tasarım değişikliği spec değişikliğidir (R-08).
- **Accessibility:** Tüm akış klavyeyle yapılabilir (Tab sırası: e-posta → parola → Giriş yap; karnede
  menü → Çıkış); alanların görünür etiketleri var; hata mesajları ekran okuyucuya duyurulur; odak
  görünürdür; metin kontrastı en az 4.5:1; dokunma hedefleri en az 44 px.

## Constraints & out of scope

- Sensitive area: Kimlik
- Sensitive area: Tenant izolasyonu ve RBAC
- Stack, sürümler ve kurallar: `docs/conventions.md`, `docs/architecture.md`, `docs/security.md`,
  `docs/testing.md`. Kesin yama sürümleri bu dilimde sabitlenir.
- Kiracı, giriş yapan kullanıcının kimliğinden çözülür (alt alan adı yok).
- Split: proposed — iskelet tek dilim (walking skeleton tanımı); kept as one — MehmetDurdu25,
  2026-12-20, netleştirme kapısında kabul edildi.
- **Out of scope:** kurum kaydı ve kullanıcı daveti, parola sıfırlama, Google/Microsoft girişi, SSO,
  IP bazlı hız sınırı (public onay dilimi), karne hesapları ve önbellek, diğer menüler/ekranlar, public
  uçlar, k6, e-posta özeti, OpenTelemetry panoları (yalnız temel kurulum planda kararlaştırılır),
  "tüm cihazlardan çık".

## Acceptance criteria

- [ ] AC-1 — Geçerli e-posta ve parolayla giriş yapan kullanıcı kendi kurumunun karnesine ulaşır; üst
  çubukta kendi kurumunun adı, kendi adı, rolü ve kurum saat dilimine göre bugünün takvim çeyreği görünür
  (S-1 → S-2); e-posta farklı büyük/küçük harfle (İ/ı içeren yazımlar dahil) yazıldığında da giriş yapılır.
- [ ] AC-2 — Hatalı parola ve kayıtlı olmayan e-posta aynı mesajı alır ("E-posta veya parola hatalı.",
  S-6); giriş yapılmaz; kayıtlı olmayan e-postada da parola doğrulaması kadar iş yapılır; gönderim sürerken
  düğme pasiftir (S-5).
- [ ] AC-3 — Aynı hesapta 15 dakika içinde 4. başarısız deneme hesabı kilitlemez; 5. kilitler; kilitliyken
  doğru parola reddedilir ve S-7 gösterilir; 15 dakika sonra doğru parolayla giriş yapılır; 4 başarısız
  denemeden sonra yapılan başarılı giriş sayacı sıfırlar (ardından gelen 4 başarısız deneme kilitlemez).
- [ ] AC-4 — Erişim yetkisi 15 dakika sonra geçersizdir ve yenileme kimliğiyle kullanıcı fark etmeden
  yenilenir; aynı yenileme kimliği ikinci kez kullanılamaz ve ikinci kullanım o oturum ailesindeki tüm
  yenileme kimliklerini geçersiz kılar; 14 gün dolmuş ya da geçersiz yenilemede
  kullanıcı S-8 ile giriş ekranına döner.
- [ ] AC-5 — Çıkış yapan kullanıcı giriş ekranına döner; çıkıştan önceki oturum bilgileriyle karneye
  erişilemez ve oturum yenilenemez; aynı kullanıcının başka cihazdaki oturumu etkilenmez.
- [ ] AC-6 — Giriş yapmamış biri karneye gitmek isterse giriş ekranına yönlendirilir; kimlik gerektiren
  her işlev kimliksiz çağrıda reddedilir.
- [ ] AC-7 — Sahip, satış, finans ve görüntüleyici rollerinden her biri karneyi açabilir.
- [ ] AC-8 — A kurumunun kullanıcısı B kurumunun bilgisini istediğinde "bulunamadı" alır (varlık
  sızdırılmaz); izolasyon kontrolü kimlik gerektiren tüm işlevleri otomatik kapsar ve kapsam dışında
  kalan yeni bir işlev testi kırmızıya düşürür.
- [ ] AC-9 — Karne S-2 boş durumunda Requirement 8'deki tüm bölümleri gösterir; yüklenirken S-3,
  yükleme başarısızsa S-4 gösterilir ve "Tekrar dene" yüklemeyi yeniden başlatır; 360 px genişlikte
  karne ve giriş ekranında yatay kaydırma yoktur.
- [ ] AC-10 — Seed komutu iki kurum × dört rol kullanıcısı oluşturur; ikinci çalıştırma kayıt sayısını
  değiştirmez; üretim ortamında çalıştırma reddedilir; repoda gerçek bir demo parolası yoktur (yalnız
  `.env.example` yer tutucusu).
- [ ] AC-11 — AD-1…AD-6'nın her biri otomatik testle doğrulanır; kasıtlı bir ihlal `scripts/check`'i
  kırmızıya düşürür.
- [ ] AC-12 — `./scripts/check` (full) ve `./scripts/check --fast` gerçek adımlarla yerelde ve CI'da
  yeşil; residue testi iki profilde temiz; her test adımı, hijyen anahtarları eklenmeden önceki ile aynı
  sayıda test çalıştırır.

## Evidence
Kanıt `./scripts/check` (full) ile yeniden üretilir; CI full green: https://github.com/mehmetdurdu/company-scorecard-v2/actions/runs/50634643576 @d992542, yerel `CHECK GREEN (full, 10 steps, 172 s)` @837e2cd. Hassas alan kriterlerinin her biri kasıtlı bozmayla RED kanıtlandı (VERIFY round 1, QA, plan `## Triage`).

| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | `AuthEndpointsTests::Login_ValidCredentials_ReturnsTokenAndOwnOrganization`, `::Login_EmailDifferentCase_Succeeds`, `::Scorecard_QuarterAndMonth_FollowOrganizationTimeZone`, `CalendarQuarterTests`, `AppShell.test.tsx`; bozma B1, B1b RED | PASS |
| AC-2 | `AuthEndpointsTests::Login_WrongPasswordAndUnknownEmail_SameProblem`, `LoginServiceTests::Login_UnknownEmail_VerifiesDummyHash`, `LoginPage.test.tsx` (S-5, S-6); bozma B2, W1 RED | PASS |
| AC-3 | `LoginServiceTests::Login_FourFailures_NotLocked`, `::Login_FifthFailure_Locks`, `::Login_AfterLockoutWindow_Succeeds`, `::Login_SuccessResetsCounter`, `::Login_ParallelFailures_StillLock`, `LoginPage.test.tsx` (S-7); bozma B3 RED | PASS |
| AC-4 | `TokenFlowTests::Access_After15Minutes_Rejected`, `::Refresh_Rotates_OldRejected`, `::Refresh_Reuse_RevokesFamily`, `::Refresh_ParallelReuse_OnlyOneWins_AndFamilyRevoked`, `::Refresh_After14Days_Rejected`, `::Refresh_RotationKeepsOriginal14DayLimit`, `apiClient.test.ts`, `LoginPage.test.tsx` (S-8); bozma B4, B4b, W2 RED | PASS |
| AC-5 | `TokenFlowTests::Logout_RevokesOnlyThisSession`, `::Logout_WithoutCookie_StillEndsThisSession`, `::Logout_WithAnotherUsersCookie_DoesNotEndTheirSession`, `AppShell.test.tsx`; bozma B5, W5 RED | PASS |
| AC-6 | `EndpointSecurityTests::EveryEndpoint_RequiresAuth_ExceptAllowList`, `router.test.tsx`; bozma B6, B6b, W3 RED | PASS |
| AC-7 | `RbacTests::Scorecard_EachRole_CanRead` (4 rol); bozma B7 RED | PASS |
| AC-8 | `TenantIsolationTests::EveryIsolatedEndpoint_OtherTenantId_Returns404`, `::EveryProtectedEndpoint_DeclaresIsolationMetadata`, `::IsolationKind_MatchesRouteParameters`, `::CurrentTenantEndpoints_ShowOnlyOwnOrganization`, `TenantFilterTests::*`, `TenantFilterArchitectureTests::TenantOwned_HaveQueryFilter`; bozma B8, B8b, B8c, B8d RED | PASS |
| AC-9 | `ScorecardPage.test.tsx` (S-2, S-3, S-4 + Tekrar dene); bozma W4 RED; 360 px ölçümü `scrollWidth=360` (giriş, karne); S-1…S-8 agent-captured, judged by MehmetDurdu25 at SHIP, 2026-12-20 | PASS |
| AC-10 | `DemoSeederTests::Seed_Twice_SameCounts`, `::Seed_InProduction_Refused`; bozma B10, B10b RED; gerçek `seed` iki kez + Production reddi gözlendi | PASS |
| AC-11 | `ArchitectureTests::*` (AD-1, 2, 3, 5, 6, mesaj kuralı, ham SQL), `TenantFilterArchitectureTests` (AD-4); kasıtlı ihlal (`parseFloat`) RED; `CHECK FAILED at test-unit @c6ec5f1` | PASS |
| AC-12 | CI full green run 50634643576 @d992542 (tüm işler); `test-min` floor 25 / 37, web 19; RESIDUE CLEAN (full + fast) @4b66844 (plan `## Build evidence`) | PASS |

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 (Approved sürümü değişmedi; R-07 sapmaları plan Amendments A-1…A-7'de) |
| Fix rounds | 3 (fix-1, fix-2 review; fix-3 VERIFY — ADR-0002) |
| Review findings: real / noise / deferred | 12 / 8 / 3 (review + VERIFY; real'lerden biri L-4 investigate → real) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (henüz yayında değil) |
