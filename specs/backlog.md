# Backlog — deferred findings

Findings triaged as **defer**: real, but fixed later by decision (`workflows/feature-development.md`,
step 7) — a human's, or `auto` by the Approvals rule (a Low/Info finding still reported after
fix-2 lands here with `Deferred by: auto`). Nothing lands here without that decision; noise is rejected in the triage record, not parked here.

- A criterion moved out at the ship gate (R-08, `→ moved to B-<n>`) lands here too, by the
  human's ship decision; the entry names the spec and criterion.
- One entry per finding, newest last. Delete the entry in the commit of the work that closes it.
- An entry that grows into new behavior becomes a spec (`specs/active/`), not a fix.

<!-- Format (labels stay English):
- **B-<n>** — <finding, one line> — Source: spec <NNNN>, review round <n> (<file:line>) — Severity: <…>
  — Recommendation: <the reviewer's action> — Deferred by: <name, or auto>, <YYYY-MM-DD>, <why>
  A decision deferred at bootstrap (its REPORT) uses Source: bootstrap <YYYY-MM-DD>.
-->

- **B-1** — Tahakkuk (hak ediş) esası: gerçekleşme metriği nakit yerine tahakkuk olabilsin (hizmet şirketleri) — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 nakit esası; pilot talep ederse kurum parametresi olarak spec'e dönüşür — Deferred by: MehmetDurdu25, 2026-12-20, pilot geri bildirimi belirleyecek
- **B-2** — Ay kapanışı kilidi: geçmiş dönem düzeltmesini kilitleme seçeneği — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 kilitsiz + EventLog "geçmiş dönem düzeltmesi" (BR-12); pilot sonrası yeniden değerlendir — Deferred by: MehmetDurdu25, 2026-12-20, pilot geri bildirimi belirleyecek
- **B-3** — Ek hedef metrikleri: yeni iş sayısı, marj, tahsilat oranı — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 yalnız tahsil edilen gelir; metrik soyutlaması genişlemeye açık tutulur — Deferred by: MehmetDurdu25, 2026-12-20, v1 kapsamı dışında
- **B-4** — Brüt (KDV dahil) gösterim tercihi — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 yalnız KDV hariç (BR-13); talep olursa kurum gösterim parametresi — Deferred by: MehmetDurdu25, 2026-12-20, muhasebe ayrımıyla tutarlılık
- **B-5** — Fiyatlama: kurum başı sabit mi, kullanıcı başı mı — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: satış kararı; v1 kodunu etkilemez, giriş fiyatı düşük tutulmalı — Deferred by: MehmetDurdu25, 2026-12-20, ürün/satış kararı
- **B-6** — Public onayın hukuki değeri (e-imza değil, sipariş teyidi) — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: public onay spec'inden önce hukuk görüşü; onay sayfasında sözleşme şartlarına bağlayan metin — Deferred by: MehmetDurdu25, 2026-12-20, hukuk görüşü bekleniyor
- **B-7** — KVKK: aydınlatma metni, veri işleme sözleşmesi, silme/dışa aktarma hakları — Source: bootstrap 2026-12-20 (docs/security.md) — Severity: —
  — Recommendation: hukuk görüşü; kimlik spec'inde aydınlatma metni için yer ayrılır — Deferred by: MehmetDurdu25, 2026-12-20, hukuk görüşü bekleniyor
- **B-8** — Çoklu sekmede eşzamanlı refresh sahte yeniden kullanım tespiti üretebilir (sekmeler kapanıp geri yüklenince hepsi S-8'e düşer) — Source: spec 0001 review round 1, L-5 — Severity: Low
  — Recommendation: kısa yeniden kullanım tolerans penceresi ya da sekmeler arası kilit (Web Locks / BroadcastChannel); M-1 düzeltmesiyle uyumlu tasarlanır — Deferred by: MehmetDurdu25, 2026-12-20, spec çoklu sekmeyi kapsamıyor
- **B-9** — Refresh'te telafi edici iptaller (yeniden kullanım iptali, halef eklendikten sonraki kontrol) isteğin `CancellationToken`'ına bağlı; istek tam o anda iptal edilirse ailenin access token'ları 15 dakikaya kadar geçerli kalabilir — Source: spec 0001 review round 2, I-1 — Severity: Info
  — Recommendation: telafi edici yazmalarda `CancellationToken.None`; B-8 ile birlikte ele alınır — Deferred by: MehmetDurdu25, 2026-12-20, pencere çok dar ve etki token ömrüyle sınırlı
- **B-11** — Yetki ihlali denemeleri (403: rol ya da kaynak sahipliği reddi) olay kaydına güvenlik olayı olarak yazılmıyor (docs/security.md A09) — Source: spec 0002 review round 1, L-5 (`src/ScoreCard.Application/Quotes/QuoteAccess.cs:39-47`) — Severity: Low
  — Recommendation: pipeline seviyesinde kesitsel "güvenlik olayı" yazımı, ayrı spec — Deferred by: MehmetDurdu25, 2026-12-21, kesitsel konu, spec 0002 kapsamı dışında
- **B-12** — Salt-ekleme trigger'ları `TRUNCATE`'i kapsamıyor (`quote_revisions`, `event_log`) — Source: spec 0002 review round 1, I-2 (`20261220145949_QuotesCustomersEventLog.cs:193-203`) — Severity: Info
  — Recommendation: `BEFORE TRUNCATE … FOR EACH STATEMENT` trigger'ı ya da uygulama rolünden TRUNCATE yetkisini almak; bir sonraki migration'da — Deferred by: MehmetDurdu25, 2026-12-21, DB erişimi gerektiriyor; ucuz sertleştirme sonraya
- **B-14** — `docs/testing.md` Determinism bölümündeki `VITE_TEST_MODE` anahtarını uygulama okumuyor (yalnız `prefers-reduced-motion` CSS'i var) — Source: spec 0002 verify round 1, I-4 (`docs/testing.md`) — Severity: Info
  — Recommendation: doküman ya da kod hizalanır (test modu anahtarı eklenir ya da doküman gerçek mekanizmayı anlatır) — Deferred by: MehmetDurdu25, 2026-12-21, 0001'den kalma; bu spec'in kapsamı dışında
- **B-15** — Teklif paneli: yazma sürerken başka satır seçilir ya da filtre değişirse, yanıt gelince `onPinned` eski teklifi yeniden sabitliyor — Source: spec 0002 review round 4, L-1 (`web/src/pages/PipelinePage.tsx`, `web/src/quotes/useQuote.ts`) — Severity: Low
  — Recommendation: yalnız seçim değişmediyse sabitle (`setSelectedId((c) => c ?? id)` + yazma anındaki filtre karşılaştırması), yanıt gelmeden tıklayan bir test ekle
- **B-16** — Teklif hattı: filtre değişince seçimin ilk satıra sıfırlanması (`changeFilters` → `setSelectedId(null)`) testle korunmuyor; kaldırılınca `PipelinePage.test.tsx` yeşil kalıyor — Source: spec 0002 verify round 2, L-1 (`web/src/pages/PipelinePage.tsx`) — Severity: Low
  — Recommendation: "filtre değişince ilk satır seçilir" bileşen testi ekle (sabit/kapanmış teklif varken de)
- **B-17** — Yeni teklif formu: boş Başlık hatası istemcide denetlenmiyor, ilk gönderimde görünmüyor; sunucudan ikinci gönderimde geliyor — Source: spec 0002 verify round 2, I-1 (`web/src/quotes/NewQuoteForm.tsx`) — Severity: Info
  — Recommendation: istemci doğrulamasına başlık zorunluluğunu ekle, tüm alan hataları tek gönderimde görünsün
- **B-18** — `job/quote-converted` yanıtı yalnız `İŞ-NNN` taşıyor; web adresi (`IS-NNN`) kendisi türetiyor, `JobNumber.ToAddress` kuralı istemcide yineleniyor — Source: spec 0003, review round 1, I-3 (`web/src/jobs/OpenJobForm.tsx:51`) — Severity: Info
  — Recommendation: `job/quote-converted` yanıtına `address` alanı ekle; istemci onu kullansın — Deferred by: MehmetDurdu25, 2026-12-22, davranış doğru, kriterleri etkilemiyor; sonraki iş diliminde
- **B-19** — Satır içi metin bağlantıları ("İş açıldı: İŞ-NNN", "Kaynak teklif" bağlantısı) 44 px dokunma hedefinin altında (h=17 px); spec istisna tanımlamıyor, WCAG 2.5.8 satır içi bağlantıları muaf tutar — Source: spec 0003, verify round 1, L-2 (`web/src/quotes/QuotePanel.tsx`, `web/src/jobs/JobPanel.tsx`) — Severity: Low
  — Recommendation: ürün sahibi karar versin: spec'e satır içi bağlantı istisnası (R-08) ya da bağlantılara padding — Deferred by: MehmetDurdu25, 2026-12-22, diğer kontrollerin hepsi ≥ 44 px; kural kararı ürün sahibinin
- **B-20** — 360 px'te kısa sayfalarda (ör. Görüntüleyici'nin S-11'i) menü bloğu ayrışıyor: marka üstte, "Karne" ~100 px aşağıda; işlev bozulmuyor — Source: spec 0003, verify round 2, I-1 (`web/src/styles/app.css`) — Severity: Info
  — Recommendation: ≤ 640 px `.sidebar` kuralına `align-content: flex-start` eklensin — Deferred by: MehmetDurdu25, 2026-12-23, yalnız görsel; yatay taşma yok, tüm kontroller erişilebilir
- **B-21** — Aylık tekrarlı · süresiz dağıtım şablonu: sonu olmayan sözleşmede "satır toplamı = sözleşme tutarı" kuralı tanımsız; satırların ileriye 12 ay üretilip kendiliğinden uzatılması (BR-11) — Source: spec 0004 clarify S4 — Severity: —
  — Recommendation: ayrı spec; süresiz işte sözleşme tutarının anlamı (aylık tutar mı, ufuk toplamı mı) ve uzatma tetikleyicisi orada kararlaştırılır — Deferred by: MehmetDurdu25, 2026-12-26, tutar modelini değiştiren karar; 0004 kapsamı dışında
- **B-22** — Gelir planı kaydı: sonlu iş kontrolünden sonra ama yazmadan önce iş kapanırsa yanıt "Bu iş siz bakarken değişti" olur, "İş sonuçlanmış, değiştirilemez" değil; plan korunur — Source: spec 0004, plan check round 1, I-1 (`src/ScoreCard.Application/Jobs/TransitionJob.cs:65-68` deseni) — Severity: Info
  — Recommendation: concurrency catch bloğunda işi yeniden okuyup sonluysa `job/closed` döndür — Deferred by: MehmetDurdu25, 2026-12-26, dar yarış penceresi; spec'in sıralı senaryosu (AC-9) sağlanıyor
- **B-23** — Gelir planı editörü: önizleme ağ ya da 5xx hatasıyla dönerse toplam alanı "Toplam denetleniyor…" yazısında kalır, hata mesajı ve yeniden dene yolu yok; kayıt pasif kalır (fail-closed) — Source: spec 0004, review round 1, L-2 (`web/src/jobs/useRevenuePlan.ts`, `RevenuePlanEditor.tsx` Total) — Severity: Low
  — Recommendation: engelleyici olmayan önizleme hatasında "Toplam denetlenemedi" + "Yeniden dene" — Deferred by: MehmetDurdu25, 2026-12-26, kabul ölçütü bozulmuyor; kayıt kapalı kaldığı için para riski yok
- **B-24** — Gelir planı API: okunamayan `template` ya da `firstPeriod` satır hatalarını aynı yanıtta gizler (Req. 14 "tek gönderim", yalnız doğrudan istekte) — Source: spec 0004, review round 1, L-3 (`src/ScoreCard.Application/Jobs/SaveRevenuePlan.cs:52-57`, `Job.cs` SetRevenuePlan) — Severity: Low
  — Recommendation: şablon/dönem hatalarını satır hatalarıyla `Job.Merge` içinde birleştir — Deferred by: MehmetDurdu25, 2026-12-26, editör her zaman geçerli şablon gönderir; AC-5 karşılanıyor
- **B-25** — Gelir planı editörü: "Satırlar yeniden oluşturulsun mu?" penceresi odağı "Yeniden oluştur"a verir, kapanınca odak tetikleyen düğmeye dönmez — Source: spec 0004, review round 1, I-1 (`web/src/jobs/RevenuePlanEditor.tsx` RegenerateConfirm) — Severity: Info
  — Recommendation: ilk odak "Vazgeç", kapanınca odak "Satırları oluştur"a — Deferred by: MehmetDurdu25, 2026-12-26, Escape ile kapanma şartı karşılanıyor
- **B-26** — Gelir planı editörü: "+ Satır ekle" ile eklenen boş satır, kullanıcı yazmadan "Tutar bir sayı olmalı." hatasını gösterir — Source: spec 0004, VERIFY round 1, I-1 (`web/src/jobs/RevenuePlanEditor.tsx` addRow, önizleme) — Severity: Info
  — Recommendation: boş tutarlı satırı önizlemeye göndermeden "eksik" say ya da hatayı alana dokunulunca göster — Deferred by: MehmetDurdu25, 2026-12-26, kurallar ve kayıt doğru; UX inceliği
- **B-27** — Gelir planı editörü: satır sütunları `rem`, alt alta dizilme eşiği `px` (`@container plan-lines (max-width: 379px)`); tarayıcı varsayılan yazı boyutu büyütülünce (ör. 20 px) 380–455 px kutularda satır taşar, `overflow: hidden` ile "Satırı sil" kırpılabilir; ayrıca masaüstünde 1440 px'te kutu eşiğin yalnız 1 px üstünde (380 px), 1280–1430 px'te satırlar alt alta dizilir ve sütun başlığı gizlenir — Source: spec 0004, review round 4, I-1; VERIFY round 2, I-1 (`web/src/styles/app.css` .plan-line, @container) — Severity: Info
  — Recommendation: eşiği rem ver (ör. `max-width: 23.7rem`) ya da sütunları px'e çevir; panel/editör genişliğini tasarım kararı olarak ele al — Deferred by: MehmetDurdu25, 2026-12-26, varsayılan yazı boyutunda AC-14 sağlanıyor; 4. düzeltme turu R-06 ister

- **B-28** — Tahsilat komutları: `CollectionLines.FindAsync` işi yükler ama döndürmez, handler işi ikinci kez sorgular (fazladan bir veritabanı gidiş-dönüşü); `Job.RecordCollection` dönüşü (`Error?`) yok sayılır — bugün ulaşılamaz (İPTAL önce reddedilir) — Source: spec 0005, review round 1, I-1 (`src/ScoreCard.Application/Jobs/CollectRevenueLine.cs:62`, `UncollectRevenueLine.cs:54`) — Severity: Info

- **B-29** — Panel kod yorumu geri alma düğmesini eski metniyle ("Geri al") anıyor; düğme artık "Tahsilatı geri al" — Source: spec 0005, review round 2, I-1 (`web/src/jobs/JobPanel.tsx:93`) — Severity: Info

- **B-30** — `CollectionConcurrencyTests::ParallelCollections_OneWins_TotalKept` yarışı olasılıksal sınar: `CollectRevenueLine` içindeki `DbUpdateConcurrencyException` yakalaması kaldırılınca sınıf koşusunda yeşil kalabiliyor (tek başına 3/3 kırmızı); istekler bir bariyerle aynı anda okutulursa yarış deterministik olur — Source: spec 0005, VERIFY round 1, L-1 (`tests/ScoreCard.Integration.Tests/CollectionConcurrencyTests.cs:35-50`) — Severity: Low

- **B-31** — Aynı `Position`'da iki satır olursa (kalan satır tahsil edilen satırla aynı konumu alırsa) sıra fiziksel sıraya kalır ve bunu yakalayan test yok; testler konumların benzersizliğini de assert edebilir — Source: spec 0005, VERIFY round 1, L-2 (`src/ScoreCard.Application/Jobs/CollectRevenueLine.cs:64,72`, `GetJob.cs:116`) — Severity: Low

- **B-32** — Seed'de "kuruşlu yarıda fazla kuruş kalan satırda kalır" (Req. 14) kuralı demo tutarları çift kuruş olduğu için hiç tetiklenmiyor ve sınanmıyor — Source: spec 0005, VERIFY round 1, L-3 (`src/ScoreCard.Infrastructure/Seed/DemoSeeder.cs`) — Severity: Low

- **B-33** — 1280 px'te İşler listesi sıkışıyor: A-5'in `.split-jobs` panele yer açınca liste 620 → 508 px, ilk sütun 166 → 100 px; uzun iş adları 4 satıra bölünüyor, satırlar 108–141 px. Taşma yok, okunuyor. Liste sütunlarına en küçük genişlik ya da panel/liste oranı ayarı — Source: spec 0005, VERIFY round 2, L-1 (`web/src/styles/app.css` `.split-jobs`) — Severity: Low

- **B-34** — Karne önbelleği: karne her açılışta hesaplanır (hedef kartı ve geciken kartı birer toplu sorgu); `SaveTargets`, tahsilat ve geri alma komutları dönemin karne anahtarlarını düşürmeli (`docs/architecture.md`) — Source: spec 0006, plan R5 — Severity: —

- **B-35** — Mali yıl başlangıcı kurum ayarı: v1'de mali yıl takvim yılı, çeyrekler takvim çeyrekleri; ayarla hedef yılı ve karne çeyreği mali yıla göre kayar — Source: spec 0006, S2 — Severity: —

- **B-36** — k6 yük senaryosu: public teklif uçlarında (görüntüleme, onay) rate limit ve 429 davranışı yük altında; `scripts/check.conf` `load` adımı hâlâ yorum — Source: spec 0008, plan check round 1, I-1 — Severity: — — Deferred by: MehmetDurdu25, 2027-01-02

- **B-37** — Public uç anomalisi güvenlik logu: geçersiz token ve 429 için token içermeyen uyarı logu (`docs/security.md`, Loglama) — Source: spec 0008, plan check round 1, I-3 — Severity: — — Deferred by: MehmetDurdu25, 2027-01-02

- **B-38** — Public görüntüleme ucunda iki limit (IP 30/dk + token 10/dk) tek policy ile bağlanamaz: `PartitionedRateLimiter.CreateChained` ya da `/public` yollarına sınırlı GlobalLimiter; `docs/conventions.md` Known traps adayı — Source: spec 0008, plan check round 2, I-3 — Severity: — — Deferred by: MehmetDurdu25, 2027-01-02 (BUILD notu; 0008 BUILD'inde uygulanır, A-n)

- **B-39** — Public sayfa isteği StrictMode dev'de iki kez atılırsa görüntülenme sayısı ikiye katlanır: `useEffect` fetch değil TanStack `useQuery` — Source: spec 0008, plan check round 2, I-4 — Severity: — — Deferred by: MehmetDurdu25, 2027-01-02 (BUILD notu; 0008 BUILD'inde uygulanır, A-n)

- **B-40** — `EveryEndpoint_RequiresAuth_ExceptAllowList` döngüsü yalnız `{id:guid}` yer tutucusunu değiştirir; `{lineId:guid}` gibi rotalar hiçbir uçla eşleşmez ve fallback politikası yüzünden her durumda 401 alır, yani sınanmaz: her `{x:guid}` değiştirilsin + döngünün kırılabildiğini gösteren pozitif kontrol — Source: spec 0009, plan check round 1, I-1 — Severity: — — Deferred by: MehmetDurdu25, 2027-01-02

- **B-41** — Spec kayması denetimi (`scripts/status:306`, `scripts/gate:334` `region spec`) mini-spec'in `## Changed behavior` / `## Preserved behavior` bölümlerini okumuyor; plan onayından sonra CB/PB değişirse uyarı çıkmaz: bölümler drift bölgesine eklensin (framework) — Source: spec 0009, plan check round 2, I-1 — Severity: — — Deferred by: MehmetDurdu25, 2027-01-02
