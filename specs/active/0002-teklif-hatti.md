# Spec 0002 — Teklif Hattı: teklif açma, revizyon, sonuçlandırma

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0002-plan.md`
- Self-critique: done

## Intent

Satış sorumlusu tekliflerini e-posta ve Excel yerine Şirket Karnesi'nde tutar. Bir müşteri seçer ya da
oracıkta ekler, `TKF-YYYY-NNN` numaralı bir teklif açar. Müşteriden dönüş geldikçe teklife revizyon ekler
(R0, R1, …); eski sürümler silinmez ve değişmez. Sonunda teklifi kazanıldı, kaybedildi (nedeniyle) ya da
vazgeçildi olarak kapatır. GM ve satış, Teklif Hattı ekranında açık tekliflerin toplamını, durumunu,
yaşını, seçili teklifin revizyon zincirini ve dönemin kazanma oranını görür; karnedeki "Açık teklif hattı"
kartı gerçek toplamı gösterir. Başarı: pilot şirketin yeni teklifleri sisteme girer (v1 hedefi: ≥ %80) ve
açık hat toplamı karnede doğrudur. Bilinçli olarak yapılmayanlar: kazanılan tekliften iş açma sihirbazı ve
gelir planı (İş dilimi), public onay bağlantısı, Excel içe aktarım, teklif PDF'i, müşteri yönetim ekranı.

Netleştirme kararları (2026-12-20, MehmetDurdu25): S1 KAZANILDI bu dilimde var, iş açılışı İş diliminde;
S2 Satış hepsini okur, yalnız sorumlusu olduğu teklifi değiştirir, Görüntüleyici Teklif Hattı'nı görmez;
S3 müşteri teklif formunda aranıp seçilir ya da hızlı eklenir; S4 durum ve revizyon kuralları aşağıda;
S5 numara kurum × takvim yılı sayacı; S6 yaş ve kazanma oranı aşağıda; S7 masaüstü öncelikli ekran, karne
kartı, B-10 ve demo teklifleri bu dilimde. Self-critique kararları (G0–G6, 2026-12-20, MehmetDurdu25)
ilgili gereksinimlere işlendi.

## Requirements

1. **Müşteri.** Teklif bir müşteriye bağlanır. Yeni teklif formunda kurumun müşterileri unvana göre
   aranıp seçilir; listede yoksa aynı yerde yalnız unvan ve (isteğe bağlı) iletişim bilgisiyle yeni
   müşteri eklenir. Aynı kurumda aynı unvanla ikinci müşteri oluşmaz; karşılaştırma büyük/küçük harfe ve
   İ/ı farkına duyarsızdır ve baştaki/sondaki boşluklar yok sayılır. Böyle bir unvan girilirse mevcut
   müşteri önerilir. Müşteri düzenleme, etiketler ve silme bu dilimde yoktur.
2. **Teklif açma.** Teklifin alanları: başlık, müşteri, sorumlu, geçerlilik tarihi; ilk sürüm (R0) için
   tutar ve kapsam notu. Yeni teklif TASLAK durumunda açılır. Satış rolündeki kullanıcının açtığı
   teklifin sorumlusu kendisidir; Sahip sorumluyu kurumun Sahip ya da Satış rolündeki kullanıcılarından
   seçer (varsayılan kendisi). Geçerlilik tarihi zorunludur, varsayılanı bugün + 30 gün (kurumun saat
   dilimi), bugünden önce olamaz; süresi geçen açık teklif durum değiştirmez, listede "süresi geçti"
   etiketi alır. **Sorumlu değişikliği** yalnız Sahip tarafından ve yalnız açık tekliflerde yapılır;
   Satış teklifini başkasına devredemez.
3. **Numara.** Her teklif `TKF-YYYY-NNN` numarası alır: YYYY, teklifin kurumun saat diliminde oluşturulduğu
   takvim yılı; NNN o kurumun o yıldaki sıra numarası, en az üç hane (`TKF-2026-007`), 999'dan sonra
   dört hane (`TKF-2026-1000`). Numara kurum içinde tekildir, eşzamanlı oluşturmada da çakışmaz;
   değişmez. Numarada boşluk oluşmaması garanti edilmez.
4. **Revizyon.** Revizyon tutar ve kapsam notundan oluşur; tarihi ve sürüm numarası (R0, R1, …) sistem
   tarafından verilir. Revizyonlar yalnız eklenir: hiçbir sürüm düzenlenmez ya da silinmez. Teklifin
   geçerli tutarı son revizyonun tutarıdır. Revizyon TASLAK ve REVİZYONDA durumlarında eklenebilir.
5. **Durumlar.** TASLAK → GÖNDERİLDİ ("Gönder"); GÖNDERİLDİ → REVİZYONDA ("Revizyona al");
   REVİZYONDA → GÖNDERİLDİ ("Gönder"); GÖNDERİLDİ veya REVİZYONDA → KAZANILDI | KAYBEDİLDİ;
   TASLAK, GÖNDERİLDİ veya REVİZYONDA → VAZGEÇİLDİ. KAZANILDI, KAYBEDİLDİ ve VAZGEÇİLDİ sonludur:
   sonlu teklife revizyon eklenmez, durumu ve sorumlusu değişmez; böyle bir istek "Teklif sonuçlanmış,
   değiştirilemez" ile reddedilir (çakışma mesajından ayrıdır). KAYBEDİLDİ bir kayıp nedeni ister: fiyat · rakip ·
   zamanlama · diğer. İzin verilmeyen her geçiş reddedilir ve teklif değişmez.
6. **Kazanıldı.** KAZANILDI teklif ekranda "İş açılışı bekliyor" notuyla görünür; iş açılışı İş dilimine
   aittir (BR-3). Bu dilimde iş oluşmaz.
7. **Olay kaydı.** Teklif açılışı, her revizyon, her durum geçişi (kayıp nedeniyle) ve sorumlu değişikliği
   kimin yaptığı ve ne zaman yapıldığıyla kalıcı olarak kaydedilir. Bu kayıtlar değiştirilmez ve
   silinmez (BR-8, Key domain invariants). Kaydın ekranda gösterimi bu dilimde yoktur.
8. **Eşzamanlılık.** Bir kullanıcı teklife bakarken teklif başka biri tarafından değiştirildiyse (revizyon,
   durum, sorumlu) ikinci kullanıcının işlemi reddedilir ve güncel hali görmesi istenir; iki revizyon
   aynı sürüm numarasını almaz.
9. **Teklif Hattı.** Ekranda: başlık satırında açık tekliflerin (TASLAK, GÖNDERİLDİ, REVİZYONDA) son
   revizyon tutarlarının toplamı, açık teklif adedi, REVİZYONDA adedi, seçili dönemde kazanılan ve
   kaybedilen adet ve kazanma oranı; teklif listesi (başlık, numara + son sürüm, müşteri, geçerli tutar,
   durum, yaş); seçili teklifin revizyon zinciri (sürüm, tutar, kapsam notu, tarih) ve eylemleri.
   **Yaş:** açık teklifin oluşturulduğu günden bugüne geçen gün sayısı (kurumun saat dilimi); sonlu
   tekliflerde "—". **Kazanma oranı:** seçili dönemde sonuçlanan tekliflerden KAZANILDI / (KAZANILDI +
   KAYBEDİLDİ), adet bazında ve yanında tutar bazında; VAZGEÇİLDİ paydaya girmez; payda sıfırsa "—".
   **Filtreler:** Durum (Açık — varsayılan · Tümü · tek bir durum), Dönem (çeyrek; varsayılan bugünün
   çeyreği), Sorumlu (Tümü — varsayılan · bir kullanıcı). Açık teklifler dönemden bağımsız her zaman
   listelenir; sonlu teklifler (Tümü ya da sonlu durum seçiliyken) sonuçlanma tarihleri seçili çeyrekte
   ise listelenir; kazanma oranı aynı çeyreği kullanır. **Sıralama:** önce açık teklifler, sonra sonlu
   olanlar; her grupta son değişiklik en üstte. Sayfalama yoktur. Teklif Hattı her açılışta güncel veriyi
   gösterir (önbelleksiz; `docs/domain.md`, Pipeline).
10. **Roller (RBAC).** Sahip: tüm teklifleri okur ve değiştirir, sorumlu atar. Satış: kurumun tüm
    tekliflerini okur; yalnız sorumlusu olduğu teklife revizyon ekler, durumunu değiştirir; başkasının
    teklifini değiştirme girişimi "yetkiniz yok" ile reddedilir. Finans: tüm teklifleri okur, hiçbirini
    değiştirmez. Görüntüleyici: Teklif Hattı'na erişemez; menüde görmez, doğrudan adresle gelirse "erişim
    yok" durumu görür, istekleri reddedilir. Reddedilen her yazma girişiminde teklif değişmez.
11. **Kiracı izolasyonu.** Başka kurumun teklifi ya da müşterisi istendiğinde, değiştirilmek istendiğinde
    ya da yeni teklife müşteri olarak verildiğinde "bulunamadı" yanıtı döner; varlığı anlaşılmaz. Sorumlu
    olarak başka kurumun kullanıcısı seçilemez. Liste, toplamlar ve kazanma oranı yalnız kendi kurumunun
    tekliflerinden hesaplanır.
12. **Para ve sınırlar.** Tutarlar KDV hariç, kurumun para biriminde; 1 ile 999.999.999.999 arasında
    olmalıdır. Başlık ve unvan 1–200, iletişim en fazla 200, kapsam notu en fazla 2.000 karakterdir
    (baştaki/sondaki boşluklar sayılmaz). Girişte bin ayracı
    kabul edilir, kuruş varsayılan olarak girilmez; gösterim tr-TR (`₺1.840.000`). Toplamlar ve kazanma
    oranının tutar bazı kuruş kaybı olmadan hesaplanır (`docs/conventions.md`, Data rules).
13. **Karne kartı.** Karnedeki "Açık teklif hattı" kartı açık tekliflerin toplamını ve "N teklif · M'i
    revizyonda" alt satırını gösterir; açık teklif yoksa mevcut "Henüz veri yok" boş durumu kalır. Diğer
    karne kartları bu dilimde değişmez.
14. **Menü.** Sol menüye "Teklif Hattı" eklenir (Görüntüleyici hariç).
15. **Demo verisi.** Demo seed her kuruma birkaç müşteri ve farklı durumlarda (açık, revizyonlu, kazanılmış,
    kaybedilmiş) teklifler ekler; tekrar çalıştırmak kayıtları çoğaltmaz.
16. **B-10.** Üst çubuktaki "Çıkış" düğmesinin dokunma hedefi en az 44 px'tir.

## User experience

- **Flow:**
  - Menü "Teklif Hattı" → liste (varsayılan: açık teklifler, bu çeyrek, tüm sorumlular) → satıra tıkla →
    sağ panelde revizyon zinciri ve eylemler.
  - "+ Yeni teklif" → form (müşteri ara/seç veya "Yeni müşteri: <unvan>" ile ekle, başlık, tutar, kapsam
    notu, geçerlilik, Sahip için sorumlu) → "Kaydet" → liste, yeni teklif seçili, TASLAK R0.
  - Seçili teklif → "Revizyon ekle" (tutar, kapsam notu) → zincire yeni sürüm.
  - Seçili teklif → "Gönder" / "Revizyona al" / "Sonuçlandır" (Kazanıldı · Kaybedildi + neden · Vazgeçildi,
    onaylı) → durum güncellenir.
- **States:**
  - S-1 Dolu hat: başlık satırı, filtreler, liste, seçili teklifin revizyon geçmişi, "Revizyon kuralı" ve
    "Kazanılınca ne olur?" notları — artboard "1 · Teklif Hattı"
  - S-2 Boş hat (kurumda hiç teklif yok): "Henüz teklif yok" + "Yeni teklif" — artboard "2 · Boş ve durumlar"
  - S-3 Filtreye uyan teklif yok: "Bu filtreye uyan teklif yok" + "Filtreleri temizle" — artboard "2"
  - S-4 Yükleniyor (iskelet liste) — artboard "2"
  - S-5 Yüklenemedi + "Tekrar dene" — artboard "2"
  - S-6 Yeni teklif formu: boş, müşteri arama sonuçları, "Yeni müşteri: <unvan>" seçeneği, doğrulama
    hataları (alan altında), kaydediliyor (düğme pasif) — artboard "3 · Yeni teklif"
  - S-7 Revizyon ekle formu + doğrulama hatası — artboard "4 · Revizyon ve sonuçlandırma"
  - S-8 Sonuçlandır: Kaybedildi (neden seçimi zorunlu), Kazanıldı ("İş açılışı bekliyor" notu),
    Vazgeçildi onayı — artboard "4"
  - S-9 Çakışma: "Bu teklif siz bakarken değişti" + "Güncel hali göster" — artboard "4"
  - S-10 Salt okunur seçili teklif (Finans; başkasının teklifine bakan Satış; sonlu teklif): eylem
    düğmeleri görünmez — artboard "4"
  - S-11 Erişim yok (Görüntüleyici doğrudan adresle): "Bu sayfayı görüntüleme yetkiniz yok" + "Karneye
    dön" — artboard "2"
  - S-12 Karne "Açık teklif hattı" kartı dolu — artboard "5 · Karne kartı"
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/MwABenk1zChaePiFJZLr56 ,
  sabit sürüm `1797777904-bfe4` (2026-12-20, "spec 0002 mockup v1"). Kaynak: brief Ekran 2 (`docs/brief/sirket-karnesi-domain-brief-v2.pdf`,
  s. 4). Mockup'ın sonraki sürümleri bu spec'i değiştirmez; tasarım değişikliği spec değişikliğidir (R-08).
- **Accessibility:** Akış klavyeyle yapılabilir (filtreler → liste satırları → panel eylemleri; liste
  satırı Enter ile seçilir); form alanlarının görünür etiketleri var; hatalar alanla ilişkilendirilip ekran
  okuyucuya duyurulur; durum rozetleri yalnız renge dayanmaz (metin taşır); odak görünürdür; metin
  kontrastı en az 4.5:1; dokunma hedefleri en az 44 px.
- **Cihaz:** Teklif Hattı masaüstü önceliklidir; 360 px'te yatay kaydırma olmadan okunur (liste tek
  sütuna, panel listenin altına iner).

## Constraints & out of scope

- Sensitive area: Tenant izolasyonu ve RBAC
- Sensitive area: Para
- Performans: kurum başına ≤ 2.000 teklif/yıl (brief §7); Teklif Hattı bu hacimde sayfalamasız açılır.
- Split: proposed 0002 (aç, revize et, gönder, hatta gör) + 0003 (sonuçlandır, kazanma oranı, karne kartı);
  kept as one — MehmetDurdu25, 2026-12-20, durum makinesi tek bütün; hassas alan zinciri bir kez koşar.
- **Out of scope:** iş açma sihirbazı ve gelir planı (İş dilimi), public teklif bağlantısı ve onayı,
  Excel içe aktarım, teklif PDF'i, kalem bazlı teklif (adet × birim), müşteri düzenleme/silme/etiketler,
  teklif silme, olay kaydının ekranda gösterimi, kazanma oranı raporu ekranı, e-posta bildirimleri, hat
  önbelleği.

## Acceptance criteria

- [ ] AC-1 — Satış kullanıcısı mevcut bir müşteriyi seçip başlık, tutar ve geçerlilikle teklif açar;
  teklif TASLAK, R0 ve kurumun o yılki sıradaki `TKF-YYYY-NNN` numarasıyla listede seçili görünür;
  sorumlusu kendisidir.
- [ ] AC-2 — Formda listede olmayan unvan "Yeni müşteri" olarak eklenip teklif açılır; aynı unvan büyük/küçük
  harf, İ/ı ya da boşluk farkıyla yeniden girildiğinde yeni müşteri oluşmaz, mevcut müşteri önerilir.
- [ ] AC-3 — Numara: aynı kurumda art arda açılan teklifler artan numara alır; iki kurumun numaraları
  birbirinden bağımsızdır; eşzamanlı açılan teklifler farklı numara alır; yıl kurumun saat dilimine
  göredir (31 Aralık 23:30 İstanbul → o yıl); 1000. teklif `TKF-YYYY-1000` olur.
- [ ] AC-4 — Revizyon: TASLAK ve REVİZYONDA teklife eklenen revizyon bir sonraki sürüm numarasını alır ve
  geçerli tutar olur; önceki sürümler aynen kalır; GÖNDERİLDİ ve sonlu teklife revizyon eklenemez;
  hiçbir sürüm düzenlenemez ya da silinemez; eşzamanlı iki revizyon aynı sürüm numarasını almaz.
- [ ] AC-5 — Durum makinesi: Requirement 5'teki her izinli geçiş başarılıdır; diğer her geçiş (ör. TASLAK
  → KAZANILDI, KAZANILDI → herhangi bir durum) reddedilir ve teklif değişmez; KAYBEDİLDİ nedensiz
  reddedilir; KAZANILDI teklif "İş açılışı bekliyor" notuyla görünür ve iş oluşmaz.
- [ ] AC-6 — Teklif açılışı, revizyon, durum geçişi ve sorumlu değişikliği aktör ve zamanla kaydedilir;
  kayıtlar değiştirilemez ve silinemez.
- [ ] AC-7 — Başka biri teklifi değiştirdikten sonra eski haline dayanan revizyon, durum ya da sorumlu
  işlemi reddedilir (S-9) ve teklif ikinci işlemden etkilenmez.
- [ ] AC-8 — Teklif Hattı başlık satırı: açık toplam = açık tekliflerin son revizyon tutarlarının toplamı;
  açık ve REVİZYONDA adetleri doğru; kazanma oranı seçili dönemde sonuçlananlardan adet ve tutar bazında
  hesaplanır, VAZGEÇİLDİ paydaya girmez, payda sıfırsa "—"; yaş kurumun saat dilimiyle gün olarak,
  sonlu tekliflerde "—"; filtreler (durum, dönem, sorumlu) listeyi ve sayıları doğru daraltır; açık
  teklifler dönemden bağımsız görünür, sonlu teklifler sonuçlanma çeyreğine göre; sıralama Requirement 9'daki
  gibidir; süresi geçen açık teklif "süresi geçti" etiketi taşır.
- [ ] AC-9 — RBAC: Sahip her teklifi değiştirir ve açık tekliflerde sorumlu atar; Satış ve Finans sorumlu
  değiştiremez; Satış tüm teklifleri okur, yalnız
  sorumlusu olduğu teklifi değiştirir, başkasınınkini değiştirme girişimi reddedilir; Finans okur,
  hiçbir yazma işlemi yapamaz; Görüntüleyici Teklif Hattı'nın hiçbir işlevine erişemez ve menüde
  görmez; reddedilen her girişimde teklif değişmez.
- [ ] AC-10 — İzolasyon: başka kurumun teklifi ya da müşterisiyle yapılan her okuma ve yazma "bulunamadı"
  alır; başka kurumun kullanıcısı sorumlu yapılamaz; liste, toplamlar ve kazanma oranı başka kurumun
  tekliflerini içermez; Teklif Hattı'na eklenen her yeni işlev izolasyon kontrolüne otomatik girer.
- [ ] AC-11 — Geçersiz girdiler alan bazında mesajla reddedilir: boş başlık ya da müşteri, 0 ya da negatif
  tutar, 999.999.999.999'u aşan tutar, sayı olmayan tutar, 200 karakteri aşan başlık ya da unvan, 2.000
  karakteri aşan kapsam notu, bugünden önceki geçerlilik tarihi; sınır değerler (1, 999.999.999.999, 200,
  2.000 karakter) kabul edilir; sonlu teklife gelen istek "sonuçlanmış" mesajıyla reddedilir; tutarlar kuruş kaybı olmadan saklanır ve tr-TR
  biçiminde gösterilir.
- [ ] AC-12 — Ekran durumları: S-1…S-11 kullanıcı deneyimindeki gibi görünür (S-4 yükleniyor, S-5
  yüklenemedi + "Tekrar dene" çalışır, S-6 kaydederken düğme pasif); Teklif Hattı 360 px'te yatay
  kaydırma olmadan okunur.
- [ ] AC-13 — Karnedeki "Açık teklif hattı" kartı açık toplamı ve "N teklif · M'i revizyonda" satırını
  gösterir (S-12); açık teklif yokken "Henüz veri yok" kalır; değer başka kurumun tekliflerini içermez.
- [ ] AC-14 — Demo seed her kuruma müşteriler ve farklı durumlarda teklifler ekler; ikinci çalıştırma
  sayıları değiştirmez. Üst çubuktaki "Çıkış" düğmesi en az 44 px yüksekliktedir (B-10).

## Evidence
Kanıt `./scripts/check` (full) ile yeniden üretilir; CI full green: https://github.com/mehmetdurdu/company-scorecard-v2/actions/runs/50973809320 @352edb9, yerel `CHECK GREEN (full, 10 steps, 279 s)` @61ddb3e (VERIFY round 2, QA; test-unit 102, test-integration 104, web 83). Hassas alan (Tenant/RBAC, Para) kriterlerinin her biri kasıtlı bozmayla RED kanıtlandı (VERIFY round 2, QA, plan `## Triage`; önceki bozmalar plan `## Build evidence`).

| Criterion | Evidence | Status |
|---|---|---|
| AC-1 | `QuoteEndpointsTests::OpenQuote_ExistingCustomer_DraftR0NumberedOwnedBySales`; tarayıcı S-6f (TASLAK, R0, seçili); bozma `Money.Create` kuruş kesme 3/24 RED | PASS |
| AC-2 | `CustomerTitleTests`, `CustomerEndpointsTests::OpenQuote_NewCustomer_ThenSameTitleVariants_SuggestExisting`; tarayıcı S-6d; bozma ı/İ katlaması 5/7 RED | PASS |
| AC-3 | `QuoteNumberingTests::*` (sıra, iki kurum, eşzamanlı, yıl/TZ, 1000); bozma sayaç ilerlemiyor 6/8 RED | PASS |
| AC-4 | `QuoteStateMachineTests::Revision_*`, `QuoteConcurrencyTests::ParallelRevisions_DistinctNumbers`; DB `UPDATE quote_revisions` trigger reddi; bozma GÖNDERİLDİ'de revizyon RED | PASS |
| AC-5 | `QuoteStateMachineTests::Transition_EveryStatusAndAction_FollowsBr2`; API 422 `quote/closed`; tarayıcı S-8a, S-8c; bozma TASLAK→KAZANILDI 1/45 RED | PASS |
| AC-6 | `QuoteEndpointsTests::EveryWrite_AppendsEventWithActorAndTime` (aktör ≠ sorumlu); gerçek DB aktör/sorumlu ayrımı; `event_log` UPDATE/DELETE trigger reddi; bozma aktör = sorumlu 1/24 RED | PASS |
| AC-7 | `QuoteConcurrencyTests::StaleVersion_Returns409_QuoteUnchanged`; tarayıcı S-9a; bozma sürüm kontrolü kapalı 2/2 RED | PASS |
| AC-8 | `PipelineQueryTests::*` (`Expired_FromTheDayAfterValidity_NotOnTheLastValidDay`, `StatusFilter_NarrowsListAndOpenFigures_NotWinRate` dahil), `PipelinePage.test.tsx`; Ege %67 / %80 elle doğrulandı; bozmalar `<=` 1/14, VAZGEÇİLDİ paydada, yaş "0 g" 1/13, "süresi geçti" kaldırıldı 1/13 RED | PASS |
| AC-9 | `QuoteRbacTests::*`; API Satış/Finans/Görüntüleyici yazma 403, sürüm değişmedi; bozma Satış herkesin teklifini yazıyor RED | PASS |
| AC-10 | `TenantIsolationTests::*`, `QuoteEndpointsTests::Owner_FromOtherTenant_NotFound`; API başka kurum teklif/müşteri/kullanıcı 404; bozmalar TenantUsers filtresiz, `IgnoreQueryFilters` RED | PASS |
| AC-11 | `QuoteEndpointsTests::InvalidInput_FieldErrors`, `::BoundaryValues_Accepted_StoredWithoutLoss`, `PipelineQueryTests::PeriodOutOfRange_FieldError_Not500`, `money.test.ts`; bozmalar üst sınır ×10, kuruş kesme 3/24 RED | PASS |
| AC-12 | `PipelinePage.test.tsx`, `QuotePanel.test.tsx`, `NewQuoteForm.test.tsx`, `router.test.tsx`; tarayıcı S-8 tıklamasız/tıklamalı/son teklif, 360 px `scrollWidth=360`, filtreler 44 px; bozmalar `onPinned` 2/13, `pinnedOnly` 1/13 RED; S-1…S-12 agent-captured, judged by MehmetDurdu25 at SHIP, 2026-12-22 | PASS |
| AC-13 | `ScorecardPipelineCardTests::*`, `ScorecardPage.test.tsx`; tarayıcı S-12b elle toplandı, S-12c; bozma kart KAZANILDI'yı sayıyor 3/3 RED | PASS |
| AC-14 | `DemoSeederTests::Seed_Twice_SameCounts`; Ege KAYBEDİLDİ teklifi; Çıkış 360 px'te 59,4×44; bozma Ege KAYBEDİLDİ silindi RED | PASS |

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 0 (Approved sürümü değişmedi; R-07 sapmaları plan Amendments A-1…A-8'de) |
| Fix rounds | 3 (fix-1 review r1; fix-2 VERIFY r1; fix-3 review r3) |
| Review findings: real / noise / deferred | 14 / 10 / 7 (review 4 tur + VERIFY 2 tur; +1 investigate, kod değişikliği gerekmedi) |
| Regressions introduced | 0 |
| Bugs escaped to production | 0 (henüz yayında değil) |
