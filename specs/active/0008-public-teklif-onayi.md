# Spec 0008 — Public teklif onayı: müşteri bağlantısı, girişsiz onay ve değişiklik isteği

- Status: Approved
- Mode: lite
- Plan: `specs/plans/0008-plan.md`
- Self-critique: done

## Intent

Satış sorumlusu teklifi müşteriye e-postayla ya da ekran görüntüsüyle iletiyor, onayı telefonda kovalıyor ve onayın
kanıtı kalmıyor. Bu dilimle Sahip ya da teklifin sorumlusu gönderilmiş bir teklif için tekil ve süreli bir müşteri
bağlantısı oluşturur, kendi kanalıyla müşteriye iletir. Müşteri bağlantıyı giriş yapmadan açar, teklifin geçerli
sürümünü görür; "Teklifi onayla" ile teklif KAZANILDI olur, "Değişiklik iste" ile notu teklife düşer ve teklif
REVİZYONDA olur. Onay, müşteriye gösterilen sürüme bağlı, değiştirilemez bir kayıttır (kim, ne zaman, hangi IP'den —
BR-15). Başarı: Satış "müşteri onayladı mı?" sorusunu ekrandan yanıtlar ve her onayın kanıtı sistemdedir. Bilinçli
olarak yapılmayanlar: sistemin e-posta göndermesi, teklif PDF'i, e-imza, müşteri portalı (bir müşterinin bütün
teklifleri), onayla otomatik iş açılışı, bağlantı süresinin kurum ayarı olması, Excel içe aktarım.

Netleştirme kararları (2027-01-02, MehmetDurdu25 — önerilerin tamamı kabul; self-critique G1–G14 da önerildiği gibi kabul): S1 müşteri onayı teklifi KAZANILDI yapar
ve "müşteri onayladı" kaydını taşır; iş açılışı 0003'teki gibi Sahip'tedir (BR-15'in "işin açılışını tetikler" ifadesi
"teklifi KAZANILDI yapar" olur); S2 hukuk görüşü (B-6) beklenmez, onay sayfasında sabit metin: "Bu onay sipariş
teyididir; elektronik imza yerine geçmez." — B-6 açık kalır; S3 müşteri teklifi kaybedildi olarak kapatamaz: "Teklifi
onayla" ve "Değişiklik iste" (zorunlu not → REVİZYONDA); kaybedildi kararı Satış'ta kalır; S4 bağlantıyı Sahip ve
teklifin sorumlusu oluşturur ve iptal eder, yalnız GÖNDERİLDİ ve REVİZYONDA teklifte; teklif başına tek etkin bağlantı,
yenisi eskisini iptal eder; geçerlilik oluşturmadan 21 gün, teklifin geçerlilik tarihini geçmez (önce gelen); onaydan ya
da teklif sonlanınca bağlantı işlem yaptırmaz; S5 sistem e-posta göndermez, yalnız "Kopyala"; S6 müşteri kurum adını,
teklif numarasını ve başlığını, müşteri unvanını, geçerli sürümün numarasını, tutarını (KDV hariç), kapsam notunu,
sürüm tarihini, geçerlilik tarihini ve satış sorumlusunun adını görür; eski sürümleri, iç notları ve başka kullanıcı
bilgilerini görmez; onaylarken adını soyadını yazar ve "okudum, onaylıyorum" kutusunu işaretler; S7 tasarım 0002
mockup'ına eklenen artboard 6–8.

## Requirements

1. **Müşteri bağlantısı bölümü.** Teklif Hattı panelinde, revizyon geçmişinin altında "Müşteri bağlantısı" bölümü
   durur. Bölüm teklifin bağlantı durumunu gösterir: bağlantı yok · etkin (oluşturan, oluşturma tarihi, son
   geçerlilik, görüntülenme sayısı ve son görüntülenme) · süresi doldu · iptal edildi · müşteri onayladı (ad, zaman,
   sürüm, tutar) · müşteri değişiklik istedi (ad, zaman, sürüm, not).
2. **Bağlantı oluşturma.** Sahip ve teklifin sorumlusu Satış, GÖNDERİLDİ ya da REVİZYONDA teklifte "Bağlantı oluştur"
   ile bağlantı oluşturur. Tam bağlantı yalnız oluşturulduğu anda, "Kopyala" düğmesiyle birlikte gösterilir; sistem
   onu bir daha gösteremez (G3). Bölüm bunu söyler: "Bağlantı yalnız şimdi gösterilir." TASLAK teklifte düğme yoktur,
   yerine "Önce teklifi gönderin" yazar. Sonlu teklifte bağlantı oluşturulamaz.
3. **Tek etkin bağlantı.** Bir teklifin aynı anda tek etkin bağlantısı olur. Etkin bağlantı varken "Yeni bağlantı
   oluştur" eskisini iptal eder ve yenisini gösterir. "Bağlantıyı iptal et" onay ister ("Bağlantı iptal edilsin mi?");
   onaylanınca bağlantı işlem yaptırmaz ve "Bağlantı oluştur" yeniden görünür.
4. **Geçerlilik.** Bağlantının son geçerliliği, oluşturma anından 21 gün sonrası ile teklifin geçerlilik tarihinin
   sonundan (kurumun saat diliminde o günün bitişi) önce geleni olur; bölüm ikisini de gösterir. Süre v1'de sabittir
   (G7).
5. **Public sayfa.** Bağlantıyı açan herkes, giriş yapmadan, bir sayfada şunları görür: kurumun adı, teklif numarası ve
   başlığı, müşteri unvanı, geçerli sürümün numarası (R0, R1, …), tutarı ("KDV hariç" yazılı), kapsam notu ve sürüm
   tarihi, teklifin geçerlilik tarihi, satış sorumlusunun adı. Eski sürümler, iç notlar, kayıp nedenleri, başka teklif
   ya da kullanıcı bilgisi gösterilmez (G1). Sayfa arama motorlarına kapalıdır; bağlantı başka siteye yönlendirme
   bilgisiyle sızmaz (G13).
6. **Onay.** Teklif GÖNDERİLDİ iken müşteri adını soyadını yazar, "Teklifin R<n> sürümünü okudum; bu sürümü
   onaylıyorum." kutusunu işaretler ve "Teklifi onayla"ya basar. Onay sayfada gösterilen sürüme bağlıdır. Onaylanınca
   teklif KAZANILDI olur (sonuçlanma zamanı onay anıdır, kazanma oranı bu tarihle sayılır — G9) ve panelde "Müşteri
   onayladı: <ad>, <zaman> · R<n> ₺<tutar>. İş açılışı bekliyor." görünür; iş açılmaz (S1). Sayfa "Teşekkürler,
   onayınız alındı." ile onay özetini gösterir. Onay sayfasında sabit metin durur: "Bu onay sipariş teyididir;
   elektronik imza yerine geçmez. Onayınız adınız, zamanı ve bağlantının açıldığı IP adresiyle kaydedilir." (S2)
7. **Değişiklik isteği.** Teklif GÖNDERİLDİ iken müşteri "Değişiklik iste" ile adını soyadını ve notunu yazıp "İsteği
   gönder"e basar. Teklif REVİZYONDA olur; not, ad, zaman ve sürüm panelde görünür. Bağlantı etkin kalır; satış yeni
   revizyonu ekleyip teklifi yeniden gönderince müşteri aynı bağlantıdan yeni sürümü görür. Sayfa "İsteğiniz
   iletildi." gösterir.
8. **REVİZYONDA iken sayfa.** Teklif REVİZYONDA iken sayfa geçerli sürümün özetini gösterir, karar formu yoktur:
   "Teklif güncelleniyor. Satış sorumlunuz yeni sürümü gönderince bu sayfadan karar verebilirsiniz." (G2)
9. **Alan kuralları.** Ad soyad zorunludur, baştaki ve sondaki boşluk kırpılır, 2–100 karakterdir. Onayda kutu
   işaretli olmalıdır. Değişiklik notu zorunludur, kırpılır, en çok 1.000 karakterdir. Geçersiz alanlar alan bazında,
   tek gönderimde, alanın altında mesajla reddedilir; hiçbir şey kaydedilmez (G5).
10. **Sürüm değiştiyse (BR-15).** Müşteri sayfayı açtıktan sonra teklifin geçerli sürümü ya da durumu değiştiyse karar
    reddedilir: "Bu teklif siz bakarken güncellendi. Kararınız kaydedilmedi." ve sayfa güncel hali gösterir. Aynı anda
    gelen iki karardan (iki sekme, iki kişi) yalnız biri işlenir; ikincisi aynı mesajı alır.
11. **Son durumlar.** Onaylanmış teklifin bağlantısı, son geçerliliğine kadar açıldığında onay özetini gösterir (kim,
    ne zaman, sürüm, tutar), form göstermez. Bağlantı süresi dolmuş, iptal edilmiş, yerine yenisi oluşturulmuş ya da
    teklif kaybedildi / vazgeçildi olmuşsa, ya da bağlantı hiç yoksa sayfa tek bir mesaj gösterir: "Bu bağlantı
    geçerli değil" — nedeni ve teklifin varlığı anlaşılmaz; tutar görünmez (G4).
12. **Olay kaydı.** Bağlantının oluşturulması ve iptali (kim, ne zaman), her sayfa açılışı (zaman, IP), onay ve
    değişiklik isteği (müşterinin yazdığı ad, zaman, IP, sürüm, not) kalıcı olarak kaydedilir; kayıtlar değiştirilmez
    ve silinmez (BR-8). Müşteri kararıyla olan durum geçişinin aktörü "Müşteri: <ad> (bağlantı)" olarak kaydedilir
    (G9). Görüntülenme sayısı her açılışı sayar, yenileme dahil (G6).
13. **Roller (RBAC).** Bağlantıyı Sahip ve teklifin sorumlusu Satış oluşturur ve iptal eder; sorumlu olmayan Satış ve
    Finans bölümü salt okunur görür (düğme yok), istekleri "yetkiniz yok" ile reddedilir; Görüntüleyici Teklif
    Hattı'na 0002'deki gibi erişemez. Sorumlu değişince etkin bağlantı geçerli kalır, sayfa yeni sorumlunun adını
    gösterir (G8).
14. **Kiracı izolasyonu.** Bağlantı tek bir teklife bağlıdır ve yalnız onu gösterir. Başka kurumun teklifi için
    bağlantı oluşturma, iptal ya da bağlantı bilgisini okuma isteği "bulunamadı" döner. Public sayfa hiçbir iç isteğe
    yetki vermez.
15. **Kötüye kullanım sınırı.** Sayfa açılışı IP başına dakikada 30, bağlantı başına dakikada 10; karar bağlantı başına
    dakikada 5 ile sınırlıdır (`docs/security.md`). Sınır aşılınca sayfa "Çok fazla deneme yapıldı. Lütfen bir dakika
    sonra yeniden deneyin." gösterir; hiçbir şey kaydedilmez (G12).
16. **Demo seed.** Seed bir GÖNDERİLDİ teklif için etkin bağlantı ve bir KAZANILDI teklif için müşteri onayı kurar;
    ikinci çalıştırma yeni bağlantı, onay ya da olay kaydı oluşturmaz. Seed'in bağlantısı demo ortamında çalışır.

## User experience

- **Flow:**
  - Sahip / sorumlu Satış: Teklif Hattı → GÖNDERİLDİ teklif → panelde "Müşteri bağlantısı" → "Bağlantı oluştur" →
    "Kopyala" → bağlantıyı kendi kanalıyla müşteriye iletir.
  - Müşteri: bağlantıyı açar → teklif özeti → adını yazar, kutuyu işaretler → "Teklifi onayla" → "Teşekkürler,
    onayınız alındı."
  - Müşteri: → "Değişiklik iste" → ad + not → "İsteği gönder" → "İsteğiniz iletildi."
  - Sahip / sorumlu Satış: panelde müşteri kararını görür; onaylıysa iş açılışı 0003'teki gibi Sahip'te.
  - Sahip / sorumlu Satış: "Bağlantıyı iptal et" → onay → "İptal et"; ya da "Yeni bağlantı oluştur".
- **States:**
  - L-1 Bağlantı yok: açıklama + "Bağlantı oluştur" + geçerlilik notu — artboard "6 · Müşteri bağlantısı (spec 0008)"
  - L-2 Yeni oluşturuldu: tam bağlantı, "Kopyala", "Bağlantı kopyalandı.", "yalnız şimdi gösterilir" uyarısı — artboard "6"
  - L-3 Etkin: oluşturan, son geçerlilik, görüntülenme; "Yeni bağlantı oluştur", "Bağlantıyı iptal et" — artboard "6"
  - L-4 İptal onayı — artboard "6"
  - L-5 Müşteri onayladı (KAZANILDI, İş açılışı bekliyor) — artboard "6"
  - L-6 Müşteri değişiklik istedi (REVİZYONDA, not) — artboard "6"
  - L-7 Salt okunur (Finans, sorumlu olmayan Satış); süresi doldu / iptal edildi; TASLAK teklif — artboard "6"
  - P-1 Public sayfa: teklif özeti + karar formu — artboard "7 · Public teklif onayı (spec 0008)"
  - P-2 Değişiklik isteği formu; alan hataları (ad boş, kısa ya da uzun; kutu işaretsiz; not boş ya da uzun) — artboard "7"
  - P-3 "Bu teklif siz bakarken güncellendi" — artboard "7"
  - P-4 Onaylandı (teşekkür ve onay özeti; sonraki açılışlarda da) — artboard "8 · Public sayfa durumları, 360 px (spec 0008)"
  - P-5 Değişiklik isteği alındı — artboard "8"
  - P-6 Bu bağlantı geçerli değil — artboard "8"
  - P-7 Çok fazla deneme — artboard "8"
  - P-8 Yükleniyor; gönderirken düğmeler ve alanlar pasif ("Gönderiliyor…") — artboard "8"
  - P-9 Sayfa yüklenemedi + "Yeniden dene" — artboard "8"
  - P-10 REVİZYONDA: özet + "Teklif güncelleniyor…", form yok — artboard "8"
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/MwABenk1zChaePiFJZLr56 , sabit sürüm
  `1798881853-a4ca` (2027-01-02, "spec 0008 mockup v1"), artboard 6–8; Teklif Hattı panelinin genel düzeni aynı
  mockup'ın artboard 1 ve 4'ündedir (0002, `1797777904-bfe4`). Mockup'taki bağlantı metni ("karne.app/t/…") örnektir.
  Mockup'ın sonraki sürümleri bu spec'i değiştirmez; tasarım değişikliği spec değişikliğidir (R-08).
- **Accessibility:** Public sayfa klavyeyle tamamlanır (ad → kutu → "Teklifi onayla" → "Değişiklik iste"); alanların
  görünür etiketleri var; hatalar alanla ilişkilendirilir ve ekran okuyucuya duyurulur; sonuç mesajları (P-3, P-4, P-5,
  P-7) duyurulur. Sayfa 360 px'te yatay kaydırma olmadan okunur ve kullanılır; dokunma hedefleri ≥ 44 px; metin
  kontrastı ≥ 4,5:1; onay düğmesi renge ek olarak metniyle ayırt edilir. Panel bölümünde "Kopyala" sonrası durum
  duyurulur; iptal onayında odak pencereye geçer, kapanınca tetikleyen düğmeye döner.

## Constraints & out of scope

- Sensitive area: Public teklif bağlantısı
- Sensitive area: Tenant izolasyonu ve RBAC
- Güvenlik: `docs/security.md` Public teklif bağlantısı ve Rate limiting bölümleri bağlayıcıdır (256-bit rastgele,
  URL-safe token; yalnız özeti saklanır; bağlantı adresi hiçbir loga yazılmaz; `Referrer-Policy: no-referrer`).
- Performans: public sayfa < 1 sn'de açılır (kurum başına ≤ 10 kullanıcı, brief §7).
- Split: proposed 0008a bağlantı yönetimi + 0008b public sayfa (≈ 14 AC, iki yüzey); kept as one — MehmetDurdu25,
  2027-01-02, sayfasız bağlantının ve bağlantısız sayfanın tek başına değeri yok; hassas alan zinciri bir kez koşsun
  (0007 G9 emsali) (G10).
- Domain etkisi: `docs/domain.md` BR-15 "Onay kaydı değiştirilemez ve işin açılışını tetikler" → "Onay kaydı
  değiştirilemez ve teklifi KAZANILDI yapar; iş açılışı Sahip'tedir (spec 0008, S1)"; `PublicQuoteLink` terimi bu
  kurallarla netleşir. `docs/security.md` "süre varsayılan 21 gün (kurum ayarı)" → v1'de sabit 21 gün, teklif
  geçerliliğini geçmez; RBAC matrisi değişmez (G11).
- Brief çelişkisi: brief Ekran 4 "revizyon zinciri müşteriye de görünür" der; bu spec yalnız geçerli sürümü gösterir
  (S6, G1).
- **Out of scope:** sistemin e-posta ya da SMS göndermesi; teklif PDF'i; e-imza ve kimlik doğrulama; müşteri portalı;
  onayla otomatik iş açılışı; müşterinin teklifi reddetmesi (kaybedildi); bağlantı süresinin kurum ayarı; çoklu dil;
  sayfada kurum logosu ve marka renkleri; KVKK aydınlatma metni (B-7); hukuk görüşü (B-6); Excel içe aktarım.

## Acceptance criteria

- [ ] AC-1 — Sahip ve teklifin sorumlusu Satış GÖNDERİLDİ ve REVİZYONDA teklifte bağlantı oluşturur; tam bağlantı yalnız
  oluşturma yanıtında ve L-2'de görünür, "Kopyala" panoya yazar ve "Bağlantı kopyalandı." duyurulur; sonraki açılışta
  bölüm L-3'ü gösterir, tam bağlantıyı göstermez; TASLAK ve sonlu teklifte oluşturma reddedilir (Req. 1–2).
- [ ] AC-2 — Tek etkin bağlantı: "Yeni bağlantı oluştur" eski bağlantıyı geçersiz yapar (eskisi P-6 gösterir); iptal
  onaydan sonra bağlantıyı geçersiz yapar; iptalden vazgeçmek hiçbir şeyi değiştirmez (Req. 3).
- [ ] AC-3 — Geçerlilik sınırları: son geçerlilik 21 gün ile teklif geçerlilik gününün bitişinden (kurum saat dilimi)
  önce gelendir; son geçerlilikten bir an önce sayfa açılır, bir an sonra P-6 gösterir (Req. 4).
- [ ] AC-4 — Public sayfa Req. 5'teki alanları gösterir ve yalnız onları: eski sürüm tutarları, kapsam notları, iç
  notlar ve başka kullanıcı bilgisi yanıtta ve sayfada yoktur; sayfa arama motorlarına kapalıdır ve yönlendirme
  bilgisi göndermez (Req. 5).
- [ ] AC-5 — Onay: GÖNDERİLDİ teklifte geçerli ad ve işaretli kutuyla "Teklifi onayla" teklifi KAZANILDI yapar,
  sonuçlanma zamanı onay anıdır, iş açılmaz; panel L-5'i, sayfa P-4'ü gösterir; bağlantı sonraki açılışlarda P-4'ü
  gösterir, form göstermez (Req. 6, 11).
- [ ] AC-6 — Değişiklik isteği: geçerli ad ve notla teklif REVİZYONDA olur, panel L-6'yı (not dahil), sayfa P-5'i
  gösterir; REVİZYONDA iken sayfa P-10'u (form yok) gösterir, karar isteği reddedilir; teklif yeniden gönderilince
  aynı bağlantı yeni sürümü ve formu gösterir (Req. 7–8).
- [ ] AC-7 — Alan kuralları: ad boş, tek karakter, 101 karakter; kutu işaretsiz; not boş ya da 1.001 karakter alan
  bazında tek gönderimde reddedilir, hiçbir şey kaydedilmez; 2 ve 100 karakter ad, 1.000 karakter not kabul edilir;
  kırpma sonrası sayılır (Req. 9).
- [ ] AC-8 — BR-15: sayfa açıldıktan sonra sürüm ya da durum değiştiyse karar P-3 ile reddedilir ve sayfa güncel hali
  gösterir; aynı anda gelen iki karardan yalnız biri işlenir, tek onay kaydı oluşur (Req. 10).
- [ ] AC-9 — Son durumlar: süresi dolmuş, iptal edilmiş, yenisiyle değiştirilmiş, hiç var olmamış bağlantı ve
  KAYBEDİLDİ / VAZGEÇİLDİ teklifin bağlantısı aynı P-6 yanıtını verir (aynı metin, tutar ve teklif bilgisi yok) (Req. 11).
- [ ] AC-10 — Olay kaydı: oluşturma, iptal, her açılış (IP, zaman), onay ve değişiklik isteği (ad, IP, zaman, sürüm,
  not) kaydedilir; kayıtlar değiştirilemez ve silinemez; durum geçişinin aktörü "Müşteri: <ad> (bağlantı)"; panelin
  görüntülenme sayısı açılış sayısına eşittir; bağlantı adresi ve token uygulama loglarında geçmez (Req. 12).
- [ ] AC-11 — RBAC: sorumlu olmayan Satış ve Finans bölümü salt okunur görür, oluşturma ve iptal istekleri "yetkiniz
  yok" ile reddedilir, bağlantı değişmez; Görüntüleyici Teklif Hattı'na erişemez; sorumlu değişince bağlantı geçerli
  kalır ve sayfa yeni sorumluyu gösterir (Req. 13).
- [ ] AC-12 — İzolasyon: başka kurumun teklifi için oluşturma, iptal ve bağlantı bilgisi okuma "bulunamadı" döner;
  bir bağlantı başka teklifi göstermez; public sayfanın erişimi hiçbir iç isteğe yetki vermez (Req. 14).
- [ ] AC-13 — Sınırlar: IP başına dakikada 31., bağlantı başına 11. açılış ve bağlantı başına 6. karar P-7 ve
  "yeniden dene" süresiyle reddedilir, hiçbir şey kaydedilmez (Req. 15).
- [ ] AC-14 — Ekran durumları L-1…L-7 ve P-1…P-10 kullanıcı deneyimindeki gibi görünür (P-8'de gönderirken pasif);
  public sayfa 360 px'te yatay kaydırmasızdır, kontroller ≥ 44 px; akış klavyeyle tamamlanır; demo seed Req. 16'daki
  bağlantı ve onayı kurar, ikinci çalıştırma yeni kayıt oluşturmaz (Req. 16, User experience).

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | |
| Fix rounds | |
| Review findings: real / noise / deferred | |
| Regressions introduced | |
| Bugs escaped to production | |
