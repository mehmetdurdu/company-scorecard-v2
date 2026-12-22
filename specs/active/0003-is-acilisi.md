# Spec 0003 — İş açılışı: kazanılan tekliften ve teklifsiz iş

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0003-plan.md`
- Self-critique: done

## Intent

Kazanılan teklif bugün "İş açılışı bekliyor" notuyla bekliyor. Bu dilimle Sahip o tekliften tek adımda bir
iş (sözleşme) açar. İş `İŞ-NNN` numarası alır, müşterisi ve sözleşme tutarı (son revizyonun tutarı)
tekliften gelir. Teklif sürecinden geçmeyen doğrudan sözleşmeler de teklifsiz iş olarak açılabilir. İş
AKTİF başlar; tamamlandı ya da iptal olarak kapanır. GM, satış ve finans "İş ve Gelir Planı" ekranında
işleri, sözleşme tutarlarını ve kaynak tekliflerini görür. Başarı: bir teklif hiçbir yoldan, eşzamanlı
denemede bile ikinci bir işe dönüşmez ve hiçbir kurum başka kurumun işini görmez. Bilinçli olarak
yapılmayanlar: gelir planı (dağıtım şablonu, aylık satırlar), tahsilat, karneye etki, iş tutarının
sonradan değiştirilmesi, Excel içe aktarım.

Netleştirme kararları (2026-12-22, MehmetDurdu25): K1 iş gelir planı olmadan açılır ve "Gelir planı
kurulmadı" notunu taşır, plan kuralı plan kurulunca (0004) geçerlidir; K2 iş açma, tamamlama ve iptal
yalnız Sahip'tir, Satış ve Finans okur, Görüntüleyici İş ekranını görmez; K3 numara kurum başına yıl
sıfırlamadan artan `İŞ-NNN`; K4 tekliften gelen tutar son revizyonun tutarıdır ve değiştirilemez, teklifsiz
işte tutar teklif kurallarıyla elle girilir, açıldıktan sonra tutar değişmez; K5 alanlar başlık, müşteri,
sözleşme tutarı, başlangıç tarihi; K6 AKTİF → TAMAMLANDI | İPTAL sonludur, iptalde isteğe bağlı not,
iptal edilen işin teklifi yeniden işe dönüşmez; K7 İş ve Gelir Planı ekranının ilk hali, teklif panelinde
"İş aç", "+ Teklifsiz iş" ve mockup.

## Requirements

1. **Tekliften iş.** Yalnız KAZANILDI durumundaki tekliften iş açılır. İşin müşterisi teklifin müşterisi,
   sözleşme tutarı teklifin son revizyonunun tutarıdır; ikisi de formda gösterilir, değiştirilemez.
   Başlık teklifin başlığıyla dolu gelir, değiştirilebilir. İş, kaynak teklifine bağlı kalır. Bir teklif
   en fazla bir işe dönüşür (BR-3): işi açılmış teklif için ikinci istek "Bu teklif zaten bir işe
   dönüştü" ile reddedilir ve mevcut işin numarası gösterilir; iki kullanıcı aynı anda denese de yalnız
   bir iş oluşur. Teklif açılan işten sonra da KAZANILDI kalır.
2. **Teklifsiz iş.** Teklife bağlı olmadan iş açılır: müşteri, başlık, sözleşme tutarı ve başlangıç
   tarihi girilir. Müşteri, teklif formundaki gibi kurumun müşterileri arasında unvana göre aranıp seçilir
   ya da aynı yerde yeni müşteri olarak eklenir; aynı unvan kuralı (büyük/küçük harf, İ/ı ve baştaki/sondaki
   boşluk farkı yok sayılır) burada da geçerlidir ve mevcut müşteri önerilir.
3. **Numara.** Her iş `İŞ-NNN` numarası alır: NNN, kurumun iş sıra numarasıdır; yıl ile sıfırlanmaz, en az
   üç hane (`İŞ-007`), 999'dan sonra dört hane (`İŞ-1000`). Numara kurum içinde tekildir, eşzamanlı açılışta
   da çakışmaz, asla tekrarlanmaz ve değişmez; boşluksuz olması garanti edilmez. Ekranda `İŞ-NNN`, adreslerde
   `IS-NNN` (ASCII) yazılır.
4. **Başlangıç tarihi.** Zorunludur, varsayılanı bugündür (kurumun saat dilimi) ve geçmiş bir tarih
   olabilir. Geçerli aralık 01.01.2000 ile bugün + 365 gün arasıdır (sınırlar dahil); gelecekte başlayacak
   sözleşme kabul edilir, aralık dışı tarih "Başlangıç tarihi 01.01.2000 ile bir yıl sonrası arasında olmalı"
   ile reddedilir.
5. **Durumlar.** İş AKTİF açılır. AKTİF → TAMAMLANDI ("Tamamlandı") ve AKTİF → İPTAL ("İptal et", isteğe
   bağlı not ile) geçişleri onaylanarak yapılır. TAMAMLANDI ve İPTAL sonludur: sonlu iş yeniden açılmaz,
   başlığı, durumu ve notu değişmez; böyle bir istek "İş sonuçlanmış, değiştirilemez" ile reddedilir.
   İptal edilen işin kaynak teklifi KAZANILDI kalır ve yeniden işe dönüşemez. Tamamlandı geçişinin ön koşulu
   yoktur: AKTİF her iş, başlangıç tarihi gelmemiş olsa da tamamlanabilir.
6. **Sözleşme tutarı.** Açıldıktan sonra değişmez. Teklifsiz işte tutar teklif tutarıyla aynı kurallara
   uyar: KDV hariç, kurumun para biriminde, 1 ile 999.999.999.999 arasında, en çok iki ondalık hane; girişte
   bin ayracı kabul edilir; kuruş kaybolmaz; gösterim tr-TR (`₺285.000`).
7. **Gelir planı yok.** Bu dilimde işin gelir planı satırı oluşmaz. Her iş "Gelir planı kurulmadı" notunu
   taşır; işin sözleşme tutarı karneye ve hedef gerçekleşmesine hiçbir yoldan akmaz. "Plan satırlarının
   toplamı = sözleşme tutarı" kuralı, plan kurulduğu andan itibaren geçerlidir (gelir planı dilimi).
8. **Olay kaydı.** İş açılışı (kaynak teklifle ya da teklifsiz), tamamlanma ve iptal (notuyla) kimin
   yaptığı ve ne zaman yapıldığıyla kalıcı olarak kaydedilir; kayıtlar değiştirilmez ve silinmez (BR-8).
   Kaydın ekranda gösterimi bu dilimde yoktur.
9. **Eşzamanlılık.** Bir kullanıcı işe bakarken iş başka biri tarafından değiştirildiyse ikinci kullanıcının
   işlemi reddedilir ve güncel hali görmesi istenir ("Bu iş siz bakarken değişti").
10. **İş ve Gelir Planı ekranı.** Başlık satırında AKTİF işlerin sözleşme tutarlarının toplamı ve AKTİF,
    TAMAMLANDI, İPTAL adetleri; iş listesi (başlık, numara, kaynak teklif numarası ya da "teklifsiz", müşteri,
    sözleşme tutarı, durum, başlangıç); seçili işin paneli (numara, müşteri, sözleşme tutarı, başlangıç,
    kaynak teklif bağlantısı, "Gelir planı kurulmadı" notu, sonlu işte kapanış tarihi, kapatan ve not,
    Sahip için eylemler). **Filtre:** Durum (Aktif — varsayılan · Tümü · tek bir durum). **Sıralama:** önce
    AKTİF, sonra sonlu işler; her grupta en son açılan en üstte. Sayfalama yoktur. Ekran her açılışta güncel
    veriyi gösterir. Başlık satırındaki toplam ve adetler tüm zamanlar içindir; bir döneme ya da seçili
    filtreye bağlı değildir.
11. **Teklif Hattı bağı.** KAZANILDI teklifin panelinde, iş açılmadıysa "İş açılışı bekliyor" notunun
    yanında Sahip için "İş aç" düğmesi görünür; iş açıldıysa not "İş açıldı: İŞ-NNN" olur ve işe bağlanır.
    İşin panelindeki kaynak teklif bağlantısı Teklif Hattı'nı varsayılan filtrelerle açar ve o teklifi
    panelde sabit gösterir; teklif listede görünmese de panel açık kalır (0002'nin sabitleme davranışı).
12. **Roller (RBAC).** Sahip: işleri okur, açar (tekliften ve teklifsiz), tamamlar ve iptal eder. Satış ve
    Finans: kurumun tüm işlerini okur, hiçbir işi açamaz ve değiştiremez; eylem düğmelerini görmez, doğrudan
    istekleri "yetkiniz yok" ile reddedilir ve iş değişmez. Görüntüleyici: İş ve Gelir Planı ekranına erişemez;
    menüde görmez, doğrudan adresle gelirse "erişim yok" durumu görür, istekleri reddedilir.
13. **Kiracı izolasyonu.** Başka kurumun işi istendiğinde ya da değiştirilmek istendiğinde, başka kurumun
    teklifinden iş açılmak istendiğinde ya da teklifsiz işe başka kurumun müşterisi verildiğinde
    "bulunamadı" yanıtı döner; varlığı anlaşılmaz. Liste, toplamlar ve iş numarası yalnız kendi kurumunun
    işlerinden hesaplanır.
14. **Sınırlar.** Başlık ve unvan 1–200 karakter, iptal notu en fazla 2.000 karakterdir (baştaki/sondaki
    boşluklar sayılmaz). Geçersiz girdiler alan bazında, tek gönderimde, alanın altında mesajla reddedilir.
15. **Menü.** Sol menüye "İş ve Gelir Planı" eklenir (Görüntüleyici hariç).
16. **Demo verisi.** Demo seed her kurum için kazanılmış tekliften açılmış 1 AKTİF iş, 1 teklifsiz AKTİF iş,
    1 TAMAMLANDI iş ve işi açılmamış 1 kazanılmış teklif içerir (gerekirse kazanılmış teklif eklenir);
    Boreas'ta ayrıca 1 İPTAL iş vardır. Tekrar çalıştırmak kayıtları çoğaltmaz.

## User experience

- **Flow:**
  - Teklif Hattı → KAZANILDI teklif → "İş aç" (Sahip) → form (başlık dolu ve değiştirilebilir; müşteri ve
    sözleşme tutarı salt okunur; başlangıç bugün) → "İşi aç" → İş ve Gelir Planı, yeni iş seçili, AKTİF.
  - Menü "İş ve Gelir Planı" → liste (varsayılan: aktif işler) → satıra tıkla → sağ panelde işin ayrıntısı.
  - "+ Teklifsiz iş" (Sahip) → form (müşteri ara/seç ya da "Yeni müşteri: <unvan>", başlık, tutar,
    başlangıç) → "İşi aç" → liste, yeni iş seçili.
  - Seçili AKTİF iş → "Tamamlandı" ya da "İptal et" (isteğe bağlı not) → onay → durum güncellenir, iş
    panelde kalır.
- **States:**
  - S-1 Dolu ekran: başlık satırı, filtre, liste, seçili işin paneli ve "Gelir planı kurulmadı" notu,
    "Sözleşme kuralı" notu — artboard "1 · İş ve Gelir Planı"
  - S-2 Kurumda hiç iş yok: "Henüz iş yok" (+ Sahip için "+ Teklifsiz iş") — artboard "2 · Boş ve durumlar"
  - S-3 Filtreye uyan iş yok: "Bu filtreye uyan iş yok" + "Filtreyi temizle" — artboard "2"
  - S-4 Yükleniyor (iskelet liste) — artboard "2"
  - S-5 Yüklenemedi + "Tekrar dene" — artboard "2"
  - S-6 Teklifsiz iş formu: boş, müşteri arama sonuçları, "Yeni müşteri: <unvan>", alan altında doğrulama
    hataları, kaydediliyor (düğme pasif) — artboard "4 · Teklifsiz iş"
  - S-7 Tamamlandı ve İptal onayı (iptal notuyla) — artboard "5 · Tamamla, iptal, salt okunur"
  - S-8 Tekliften iş aç: teklif panelinde "İş açılışı bekliyor" + "İş aç"; form; açıldıktan sonra "İş
    açıldı: İŞ-NNN"; "Bu teklif zaten bir işe dönüştü" hatası — artboard "3 · Kazanılan tekliften iş aç"
  - S-9 Çakışma: "Bu iş siz bakarken değişti" + "Güncel hali göster" — artboard "5"
  - S-10 Salt okunur iş (Satış, Finans; sonlu iş): eylem düğmeleri görünmez — artboard "5"
  - S-11 Erişim yok (Görüntüleyici doğrudan adresle): "Bu sayfayı görüntüleme yetkiniz yok" + "Karneye
    dön" — artboard "2"
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/AfmjA9UW1yHJPABNdvkbG7 ,
  sabit sürüm `1797920245-1e33` (2026-12-22, "spec 0003 mockup v1"). Kaynak: brief Ekran 3 ve Akış A
  (`docs/brief/sirket-karnesi-domain-brief-v2.pdf`, s. 3–4). Mockup'ın sonraki sürümleri bu spec'i
  değiştirmez; tasarım değişikliği spec değişikliğidir (R-08).
- **Accessibility:** Akış klavyeyle yapılabilir (filtre → liste satırları → panel eylemleri; satır Enter ile
  seçilir); form alanlarının görünür etiketleri var; hatalar alanla ilişkilendirilip ekran okuyucuya
  duyurulur; durum rozetleri metin taşır; odak görünürdür; metin kontrastı en az 4.5:1; dokunma hedefleri en
  az 44 px; onay pencereleri klavyeyle kapatılabilir.
- **Cihaz:** Masaüstü önceliklidir; 360 px'te yatay kaydırma olmadan okunur (liste tek sütuna, panel
  listenin altına iner).

## Constraints & out of scope

- Sensitive area: Tenant izolasyonu ve RBAC
- Sensitive area: Para
- Performans: kurum başına ≤ 2.000 teklif/yıl (brief §7); işler bundan az, ekran sayfalamasız açılır.
- Split: proposed 0003 tekliften iş + 0004 teklifsiz iş ve kapanış (14 AC, SIZE eşiğinin üstü); kept as one —
  MehmetDurdu25, 2026-12-22, tek yetenek (iş açılışı); hassas alan zinciri bir kez koşsun.
- **Out of scope:** gelir planı (dağıtım şablonu, aylık satırlar, kuruş farkı), tahsilat ve kısmi tahsilat,
  karneye ve hedeflere etki, iş tutarının ya da müşterisinin sonradan değiştirilmesi, iş silme, işin
  yeniden açılması, bitiş tarihi, public onayla iş açılışı (BR-15, public onay dilimi), Excel içe aktarım,
  olay kaydının ekranda gösterimi, e-posta bildirimleri.

## Acceptance criteria

- [ ] AC-1 — Sahip KAZANILDI bir tekliften iş açar: iş AKTİF, kurumun sıradaki `İŞ-NNN` numarasıyla, teklifin
  müşterisi ve son revizyon tutarıyla açılır; listede seçili görünür; teklif paneli "İş açıldı: İŞ-NNN" gösterir.
- [ ] AC-2 — KAZANILDI olmayan (TASLAK, GÖNDERİLDİ, REVİZYONDA, KAYBEDİLDİ, VAZGEÇİLDİ) tekliften iş açma
  isteği reddedilir; iş oluşmaz. İstekte gönderilen tutar ya da müşteri yok sayılır: iş her zaman teklifin
  müşterisi ve son revizyon tutarıyla açılır.
- [ ] AC-3 — Aynı tekliften ikinci iş açılamaz: ardışık ikinci istek "Bu teklif zaten bir işe dönüştü" ile
  mevcut işin numarasını döner; eşzamanlı iki istekten yalnız biri iş açar; iş iptal edilse de teklif yeniden
  işe dönüşmez.
- [ ] AC-4 — Sahip teklifsiz iş açar: mevcut müşteriyle ya da formda eklenen yeni müşteriyle; aynı unvanın
  büyük/küçük harf, İ/ı ya da boşluk varyantı yeni müşteri oluşturmaz, mevcut müşteri önerilir.
- [ ] AC-5 — Numara: aynı kurumda art arda açılan işler artan numara alır; iki kurumun numaraları birbirinden
  bağımsızdır; eşzamanlı açılan işler aynı numarayı almaz; yıl değişince numara sıfırlanmaz; 999'dan sonra
  `İŞ-1000` gelir.
- [ ] AC-6 — Durumlar: AKTİF → TAMAMLANDI ve AKTİF → İPTAL (notlu ve notsuz) başarılıdır; sonlu işe her
  geçiş "İş sonuçlanmış, değiştirilemez" ile reddedilir ve iş değişmez.
- [ ] AC-7 — Açılış, tamamlanma ve iptal aktör ve zamanla olay kaydına yazılır (aktör, işi yapan
  kullanıcıdır); kayıtlar değiştirilemez ve silinemez.
- [ ] AC-8 — Başka biri işi değiştirdikten sonra eski haline dayanan tamamlama ya da iptal "Bu iş siz
  bakarken değişti" ile reddedilir; iş değişmez.
- [ ] AC-9 — İş ve Gelir Planı ekranı: başlık satırındaki aktif toplam yalnız AKTİF işlerin sözleşme
  tutarlarının kuruş kaybı olmadan toplamıdır; adetler doğrudur; durum filtresi ve sıralama Requirement 10'a
  uyar; her iş "Gelir planı kurulmadı" notunu taşır; işin hiçbir tutarı karneye akmaz.
- [ ] AC-10 — RBAC: Sahip açar, tamamlar, iptal eder. Satış ve Finans okur; açma, tamamlama ve iptal
  istekleri reddedilir, iş ve teklif değişmez, eylem düğmeleri görünmez. Görüntüleyici menüde ekranı görmez,
  doğrudan adresle S-11'i görür, istekleri reddedilir.
- [ ] AC-11 — İzolasyon: başka kurumun işi okunmak ya da değiştirilmek istendiğinde, başka kurumun
  teklifinden iş açılmak istendiğinde ve teklifsiz işe başka kurumun müşterisi verildiğinde "bulunamadı"
  döner; liste ve toplamlar yalnız kendi kurumunun işlerini içerir.
- [ ] AC-12 — Geçersiz girdiler alan bazında tek gönderimde reddedilir: boş başlık ya da müşteri, 0 ya da
  negatif tutar, üst sınırı aşan tutar, sayı olmayan tutar, 200 karakteri aşan başlık ya da unvan, 2.000
  karakteri aşan iptal notu, eksik ya da sınır dışı başlangıç tarihi; sınır değerler (1, 999.999.999.999,
  200 ve 2.000 karakter, 01.01.2000 ve bugün + 365 gün) kabul edilir ve kuruş kaybolmadan saklanır.
- [ ] AC-13 — Ekran durumları S-1…S-11 kullanıcı deneyimindeki gibi görünür (S-4 yükleniyor, S-5 yüklenemedi
  + Tekrar dene, S-6 kaydederken düğme pasif); 360 px'te yatay kaydırma yoktur; dokunma hedefleri en az 44 px.
- [ ] AC-14 — Demo seed Requirement 16'daki işleri ekler; ikinci çalıştırma sayıları değiştirmez.

## Evidence
Kanıt `./scripts/check` (full) ile yeniden üretilir; CI full green: https://github.com/mehmetdurdu/company-scorecard-v2/actions/runs/51150486819 @342e951, yerel `CHECK GREEN (full, 10 steps, 294 s)` @d77ffe0 (test-unit 157, test-integration 173, web 123); SHIP öncesi test-integration tabanı 172 → 173 @8ba589a, `CHECK GREEN (full, 10 steps, 249 s)`, `RESIDUE CLEAN (full, 2 runs)` ve `RESIDUE CLEAN (fast, 2 runs)`. Hassas alan (Tenant/RBAC, Para) kriterlerinin her biri kasıtlı bozmayla RED kanıtlandı (plan `## Build evidence`, 19 bozma; VERIFY round 2, QA: bozma BA RED). VERIFY round 2 (QA, @342e951): AC-1…AC-14 PASS.

| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | `JobFromQuoteTests::FromWonQuote_ActiveNumberedWithQuoteCustomerAndLastRevisionAmount`, `OpenJobForm.test.tsx` ("İş açıldı: İŞ-NNN", tabloda "iş bekliyor" kalkar); `JobFromQuoteTests::Pipeline_WonQuote_AwaitingUntilItsJobOpens`; bozmalar R0 tutarı 2/14 RED, `hasJob` hep false (VERIFY r2, BA) RED | PASS |
| AC-2 | `JobStateMachineTests::FromQuote_*`, `JobFromQuoteTests::NotWonQuote_Rejected_NoJob`, `::RequestAmountAndCustomer_Ignored`; bozma KAZANILDI kontrolü yok 4/14 RED | PASS |
| AC-3 | `JobFromQuoteTests::SecondRequest_ConflictWithExistingNumber`, `JobConcurrencyTests::ParallelConversions_OneJob`, `JobFromQuoteTests::CancelledJob_QuoteNotConvertedAgain`; bozma indeks benzersiz değil 1/4 RED | PASS |
| AC-4 | `JobEndpointsTests::Direct_ExistingAndNewCustomer`, `::Direct_TitleVariant_SuggestsExisting`, `NewJobForm.test.tsx`; bozma yinelenen unvan kontrolü kapalı 3/22 RED | PASS |
| AC-5 | `JobNumberingTests::*` (sıra, iki kurum, eşzamanlı, yıl değişimi, 1000), `JobNumberTests`; bozma sayaç ilerlemiyor 5/8 RED | PASS |
| AC-6 | `JobStateMachineTests::Transition_*`, `JobEndpointsTests::Transitions_CompleteCancelWithAndWithoutNote_FinalRejected`; bozma sonlu iş kontrolü yok 1/22 RED | PASS |
| AC-7 | `JobEndpointsTests::EveryWrite_AppendsEventWithActorAndTime`, `AppendOnlyTests::EventLog_UpdateAndDelete_Rejected` (tablo düzeyi trigger, A-6); bozma durum değişikliği loglanmıyor 1/22 RED | PASS |
| AC-8 | `JobConcurrencyTests::StaleVersion_Returns409_JobUnchanged`, `JobPanel.test.tsx` (S-9); bozmalar sürüm kontrolü yok 2/4 RED, çakışma bandı yok RED | PASS |
| AC-9 | `JobListQueryTests::*` (özet, adetler, filtre, sıralama), `ScorecardPipelineCardTests::JobsDoNotChangeScorecard`, `JobsPage.test.tsx`; bozma toplam sonlu işleri sayıyor 3/6 RED | PASS |
| AC-10 | `JobRbacTests::*`, `JobAccessTests`, `AppShell.test.tsx` (menü), `JobsPage.test.tsx` (S-11), `JobPanel.test.tsx` (S-10); bozmalar teklifsiz iş okuyuculara açık 2/12, "İş aç" Satış/Finans'a görünüyor, Görüntüleyici menüde işleri görüyor RED | PASS |
| AC-11 | `TenantIsolationTests::*` (iş, teklif probları), `JobEndpointsTests::OtherTenantQuoteOrCustomer_NotFound`, `JobListQueryTests::OtherTenant_NotCounted`; bozma müşteri kurum kontrolsüz 1/22 RED | PASS |
| AC-12 | `JobStartDateTests`, `JobEndpointsTests::InvalidInput_FieldErrors`, `::BoundaryValues_Accepted_StoredWithoutLoss`, `NewJobForm.test.tsx`; bozmalar üst sınır 10 yıl 1/22, formda başlık kontrolü yok RED | PASS |
| AC-13 | `JobsPage.test.tsx`, `JobPanel.test.tsx`, `NewJobForm.test.tsx`, `OpenJobForm.test.tsx`; tarayıcı (VERIFY r2) 360 px, 4 rol × 4 sayfa + formlar `scrollWidth=360`, kontroller ≥ 44 px (satır içi bağlantılar hariç, B-19); bozmalar kaydederken onay düğmesi aktif, S-3 metni RED; S-1…S-11 agent-captured, judged by the human at SHIP | PASS |
| AC-14 | `DemoSeederTests::Seed_Twice_SameCounts` (işler dahil), `::Seed_JobsPerOrganization`; bozma Ege'de TAMAMLANDI yok 1/3 RED | PASS |

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 1 (A-1, R-08: tutar sınırı teklif kuralına çekildi; plan yeniden onaylandı) |
| Fix rounds | 3 (fix-1 review r2; fix-2 review r3; fix-3 VERIFY r1) |
| Review findings: real / noise / deferred | 5 / 5 / 3 (review 5 tur + VERIFY 2 tur; +1 investigate, R-05 ile yeniden üretilip real oldu) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (henüz yayında değil) |
