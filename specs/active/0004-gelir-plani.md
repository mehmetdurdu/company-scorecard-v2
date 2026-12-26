# Spec 0004 — Gelir planı: sözleşme tutarının aylara dağıtımı

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0004-plan.md`
- Self-critique: done

## Intent

Bugün açılan her iş "Gelir planı kurulmadı" notuyla bekliyor; sözleşme tutarının hangi aylarda gelire
dönüşeceği sistemde yok. Bu dilimle Sahip ya da Finans bir işin sözleşme tutarını aylara dağıtır: bir dağıtım
şablonu seçer (tek seferlik, N eşit taksit, elle), oluşan aylık satırları gerekirse elle düzenler ve kaydeder.
Satırların toplamı her durumda sözleşme tutarına kuruşu kuruşuna eşittir; eşit taksitte kuruş farkı son taksite
eklenir (BR-9). Başarı: hiçbir işin planı hiçbir yoldan sözleşme tutarından farklı bir toplamla kaydedilemez ve
hiçbir kurum başka kurumun planını görmez. Bilinçli olarak yapılmayanlar: tahsilat ve kısmi tahsilat, karneye ve
hedeflere etki, süresiz aylık şablon, iş açılışında şablon sorma, Excel içe aktarım.

Netleştirme kararları (2026-12-26, MehmetDurdu25): S1 bu dilim yalnız planı kapsar, satırlar BEKLİYOR doğar,
GECİKTİ hesaplanan etiket olarak gösterilir, tahsilat ayrı spec'tir ve karneden önce gelir; S2 planı Sahip ve
Finans kurar ve düzenler, Satış okur, Görüntüleyici ekrana erişemez (brief RBAC matrisindeki "Finans: tahsilat
işler" bu kararla planı da kapsayacak biçimde genişler); S3 plan yalnız işin panelinden kurulur, iş açma akışı
değişmez, plan isteğe bağlıdır; S4 şablonlar tek seferlik, N eşit taksit ve elle; "aylık tekrarlı · bitişli" eşit
taksitle aynı sonucu verdiği için ayrı şablon değildir, "aylık tekrarlı · süresiz" B-21'e ertelendi; S5 şablon
yeniden uygulanabilir ve satırlar elle düzenlenebilir, kayıt yalnız toplam sözleşme tutarına eşitse kabul edilir,
geçmiş döneme dokunan değişiklik "geçmiş dönem düzeltmesi" olarak kaydedilir (BR-12); S6 satır en az ₺0,01,
N 2–120, dönem 2000-01 ile başlangıç ayı + 120 ay arası, aynı döneme birden çok satır olabilir, en çok 120 satır;
S7 plan yalnız AKTİF işte kurulur ve düzenlenir, sonlu işin planı salt okunurdur; tasarım 0003 mockup'ına eklenen
artboard 6–8'dir.

Öz eleştiri kararları (2026-12-26, MehmetDurdu25): G1 taksit kuruşa aşağı kesilir, fark son taksite eklenir, tutar
N kuruştan azsa red; G2 şablon satırları elle değiştirilen plan "elle" olarak kaydedilir; G3 ilk kurulum geçmiş
dönem düzeltmesi sayılmaz, kurulu planda geçmiş döneme dokunan değişiklik sayılır; G4 kuruşu olan tutar kuruşla
gösterilir; G5 tek spec kalır.

Değişiklik (R-08, 2026-12-26, MehmetDurdu25): plan check round 1 M-1 — Req. 15'te seed yeni iş eklemez; teklifsiz
AKTİF iş plansız kalır, tek seferlik plan TAMAMLANDI işte gösterilir.
Değişiklik (R-08, 2026-12-26, MehmetDurdu25): plan check round 2 M-1 — eski (0003) veritabanında seed yalnız AKTİF işe
plan ekler; sonlu işe plan yazan istisna yolu açılmaz.

## Requirements

1. **Plan kurma.** AKTİF ve planı olmayan işin panelinde Sahip ve Finans "Gelir planı kur" düğmesini görür. Plan
   editörü işin numarasını, başlığını, sözleşme tutarını ve başlangıç tarihini gösterir; kullanıcı bir dağıtım
   şablonu seçer, şablon satırları oluşturur, kullanıcı satırları gözden geçirip gerekirse düzenler ve "Planı
   kaydet" ile kaydeder. Kaydedilen her satır BEKLİYOR durumundadır. Plan kaydedilince "Gelir planı kurulmadı"
   notu kalkar, panel planı gösterir. Kaydetmeden çıkmak ("Vazgeç") hiçbir şeyi değiştirmez.
2. **Şablonlar.**
   - **Tek seferlik:** dönem seçilir (varsayılan: başlangıç tarihinin ayı); tek satır = sözleşme tutarının tamamı.
   - **N eşit taksit:** taksit sayısı N (2–120) ve ilk dönem (varsayılan: başlangıç tarihinin ayı) seçilir;
     ilk dönemden başlayarak ardışık N aya birer satır oluşur. Taksit tutarı sözleşme tutarı / N'nin kuruşa
     aşağı kesilmiş halidir; kalan kuruş farkı son taksite eklenir: son taksit her zaman diğerlerine eşit ya da
     büyüktür ve fark N kuruştan azdır (₺775.000 / 6 → 5 × ₺129.166,66 + ₺129.166,70). Sözleşme tutarı N kuruştan
     azsa istek "Taksit sayısı bu tutar için çok büyük" ile reddedilir.
   - **Elle:** editör tek satırla başlar (başlangıç tarihinin ayı · sözleşme tutarının tamamı); kullanıcı satır
     ekler, siler, tutar ve dönem değiştirir.
   Şablonun oluşturduğu satırlar editörde elle düzenlenebilir. Kaydedilen satırlar seçilen şablonun ürettiği satırlardan farklıysa
   plan "elle" şablonuyla kaydedilir ve gösterilir.
3. **Toplam kuralı.** Bir plan yalnız satırlarının toplamı sözleşme tutarına kuruşu kuruşuna eşitse kaydedilir
   (BR-9). Editör toplamı ve sözleşme tutarıyla farkını canlı gösterir ("Satırların toplamı sözleşme tutarından
   ₺5.000 fazla" / "₺1.250,50 eksik"); fark varken "Planı kaydet" pasiftir. Farklı toplamla gelen kayıt isteği
   aynı mesajla reddedilir ve plan değişmez. Kuruş hiçbir hesapta, kayıtta ya da gösterimde kaybolmaz.
4. **Satır kuralları.** Satır tutarı ₺0,01 ile 999.999.999.999 arasında, en çok iki ondalık hanedir (sıfır ve
   negatif satır yoktur); girişte bin ayracı kabul edilir. Dönem bir takvim ayıdır ve Ocak 2000 ile işin başlangıç
   ayından 120 ay sonrası arasındadır (sınırlar dahil; başlangıçtan önceki ay avans olarak kabul edilir). Bir planda
   1 ile 120 satır olur. Aynı döneme birden fazla satır düşebilir. Satırlar dönem sırasıyla (aynı dönemde girilme
   sırasıyla) gösterilir.
5. **Planı düzenleme.** AKTİF ve planı olan işin panelinde Sahip ve Finans "Planı düzenle" düğmesini görür; editör
   mevcut satırlarla açılır. Kullanıcı satırları elle düzenleyebilir ya da bir şablonu yeniden uygulayabilir.
   Editörde satır varken şablon uygulamak onay ister ("Satırlar yeniden oluşturulsun mu?"); onay yalnız editördeki
   satırları değiştirir, plan kaydedilene kadar değişmez. Kayıt, planın tüm satırlarını tek seferde yeni halle
   değiştirir: ya hepsi kaydedilir ya hiçbiri. Kurulmuş bir plan kaldırılamaz (plan en az bir satır taşır).
6. **Geçmiş dönem düzeltmesi.** "Geçmiş dönem", kurumun saat dilimine göre içinde bulunulan aydan önceki dönemdir.
   İlk kurulum düzeltme sayılmaz (geçmiş başlangıçlı işin ilk planı
   düzeltme değildir). Kurulu planda eski ya da yeni hali geçmiş döneme düşen bir satırı ekleyen, silen ya da
   tutarını veya dönemini değiştiren kayıt "geçmiş dönem düzeltmesi"dir ve olay kaydına ayrıca, etkilenen dönemlerle
   yazılır (BR-12).
7. **Gösterim.** İşin panelinde planın şablonu, satırları (dönem "Ekim 2026" biçiminde, planlanan tutar, durum) ve
   toplam satırı ("= sözleşme tutarı") görünür. Durum BEKLİYOR'dur; BEKLİYOR satırın döneminin son günü kurumun saat
   diliminde bugünden önceyse satır "GECİKTİ" etiketiyle gösterilir (hesaplanır, ayrı durum değildir; BR-5). İş
   listesinde planı olmayan işin satırında "plan yok" etiketi görünür. Kuruşu olan tutar kuruşla (₺129.166,66), kuruşsuz tutar kuruşsuz (₺95.000)
   gösterilir; editörde kuruş her zaman girilebilir. Ekran her açılışta güncel veriyi gösterir.
8. **Sonlu iş.** TAMAMLANDI ya da İPTAL işin planı salt okunur gösterilir, düzenleme düğmesi görünmez; planı olmayan
   sonlu işte "Gelir planı kurulmadı" notu durur ve plan kurulamaz. Sonlu işin planına gelen yazma isteği "İş
   sonuçlanmış, değiştirilemez" ile reddedilir; editör açıkken iş sonuçlanırsa kayıt aynı mesajla reddedilir.
   İPTAL işin plan satırlarının karneye etkisi karne spec'inde kararlaştırılır.
9. **Olay kaydı.** Plan kurulması (şablon, satır sayısı) ve her plan değişikliği (eski ve yeni satırlar) kimin
   yaptığı ve ne zaman yapıldığıyla kalıcı olarak kaydedilir; geçmiş dönem düzeltmesi ayrıca işaretlenir. Kayıtlar
   değiştirilmez ve silinmez (BR-8, BR-12). Kaydın ekranda gösterimi bu dilimde yoktur.
10. **Eşzamanlılık.** Kullanıcı editördeyken iş ya da planı başka biri tarafından değiştirildiyse kayıt reddedilir
    ("Bu iş siz bakarken değişti"), plan değişmez ve kullanıcı güncel hali görür. İki kullanıcının aynı anda ilk
    planı kurmaya çalışması tek plan ile sonuçlanır.
11. **Karneye etki yok.** Plan satırları bu dilimde karneye, hedef gerçekleşmesine ve hiçbir toplam göstergeye
    akmaz; gerçekleşme yalnız tahsilattan doğar (BR-6) ve tahsilat sonraki dilimdedir.
12. **Roller (RBAC).** Sahip ve Finans: planı kurar ve düzenler. Satış: kurumun tüm işlerinin planını okur, kuramaz
    ve düzenleyemez; düğmeleri görmez, doğrudan istekleri "yetkiniz yok" ile reddedilir ve plan değişmez. Finans
    işin "Tamamlandı" ve "İptal et" eylemlerini görmez (0003 kuralı değişmez). Görüntüleyici: İş ve Gelir Planı
    ekranına erişemez (0003), plan isteklerinin hepsi reddedilir.
13. **Kiracı izolasyonu.** Başka kurumun işinin planı okunmak, kurulmak ya da düzenlenmek istendiğinde "bulunamadı"
    döner; varlığı anlaşılmaz.
14. **Doğrulama.** Geçersiz girdiler (taksit sayısı, dönem, satır tutarı, satır sayısı) alan ya da satır bazında,
    tek gönderimde, alanın altında mesajla reddedilir; toplam farkı Requirement 3'teki mesajla gösterilir.
15. **Demo verisi.** Demo seed her kurumda: tekliften açılmış AKTİF işe 3 eşit taksitli plan ve TAMAMLANDI işe tek
    seferlik plan kurar; teklifsiz AKTİF iş ve Boreas'ın İPTAL işi plansız kalır. Yeni iş eklenmez (0003'ün iş
    numaraları ve listeleri değişmez). Planlardan en az biri geçmiş döneme düşen satır (GECİKTİ etiketi) içerir. Daha
    önce (0003 ile) seed edilmiş bir veritabanında yalnız AKTİF işin planı eklenir; sonlu iş kuralı seed için de
    istisnasızdır, TAMAMLANDI işin planı yalnız sıfırdan seed edilen veritabanında oluşur. Tekrar çalıştırmak plan ve
    satırları çoğaltmaz.

## User experience

- **Flow:**
  - İş ve Gelir Planı → plansız AKTİF iş ("plan yok") → panelde "Gelir planı kur" (Sahip, Finans) → editör → şablon
    seç (tek seferlik / N eşit taksit / elle) → parametreler → "Satırları oluştur" → satırları gözden geçir,
    gerekirse düzenle → toplam "Sözleşme tutarına eşit" → "Planı kaydet" → panel planı gösterir.
  - Planlı AKTİF iş → "Planı düzenle" → editör mevcut satırlarla → satır düzenle ya da şablonu yeniden uygula (onay)
    → "Planı kaydet".
  - Satış, ya da sonlu iş: panelde plan salt okunur.
- **States:**
  - S-1 Planlı iş paneli: şablon adı, satırlar (BEKLİYOR / GECİKTİ etiketi), toplam = sözleşme tutarı, "Planı
    düzenle"; listede plansız işlerde "plan yok" — artboard "6 · Gelir planı (0004)"
  - S-2 Plansız AKTİF iş: "Gelir planı kurulmadı" + "Gelir planı kur" — artboard "7 · Plan kur ve düzenle (0004)"
  - S-3 Plan editörü: şablon seçimi, tek seferlik / N eşit taksit / elle parametreleri, düzenlenebilir satırlar,
    "+ Satır ekle", "Satırı sil", canlı toplam; kaydederken düğmeler pasif — artboard "7"
  - S-4 Toplam tutmuyor: fark mesajı, "Planı kaydet" pasif — artboard "8 · Plan durumları (0004)"
  - S-5 Şablonu yeniden uygulama onayı — artboard "8"
  - S-6 Alan ve satır hataları — artboard "8"
  - S-7 Çakışma: "Bu iş siz bakarken değişti" + "Güncel hali göster" — artboard "8"
  - S-8 Salt okunur plan (Satış; sonlu işin planı) — artboard "8"
  - S-9 Yetki reddi: "Bu işlem için yetkiniz yok. Gelir planı değişmedi." — artboard "8"
  - S-10 Kaydederken iş sonuçlanmış: "İş sonuçlanmış, değiştirilemez" — artboard "8"
  - Liste ve panelin yükleniyor, yüklenemedi, boş ve erişim yok durumları 0003'teki gibidir (0003 S-2…S-5, S-11).
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/AfmjA9UW1yHJPABNdvkbG7 , sabit sürüm
  `1798271728-780c` (2026-12-26, "spec 0004 mockup v1"), artboard 6–8. Kaynak: brief Ekran 3 ve Akış A
  (`docs/brief/sirket-karnesi-domain-brief-v2.pdf`, s. 3–4). Mockup'ın sonraki sürümleri bu spec'i değiştirmez;
  tasarım değişikliği spec değişikliğidir (R-08).
- **Accessibility:** Editör klavyeyle kullanılabilir (şablon seçimi → parametreler → satırlar → kaydet); her satır
  alanının görünür ya da erişilebilir etiketi var ("2. satır tutarı"); toplam ve fark mesajı ekran okuyucuya
  duyurulur (canlı bölge); hatalar alanla ilişkilendirilir; durum etiketleri metin taşır; odak görünürdür; metin
  kontrastı en az 4.5:1; dokunma hedefleri en az 44 px; onay pencereleri klavyeyle kapatılabilir.
- **Cihaz:** Masaüstü önceliklidir; 360 px'te yatay kaydırma olmadan okunur (editör satırları alt alta dizilir).

## Constraints & out of scope

- Sensitive area: Para
- Sensitive area: Tenant izolasyonu ve RBAC
- Performans: bir planda en çok 120 satır; ekran sayfalamasız açılır.
- Yuvarlama: eşit taksitte kesme + farkın son taksite eklenmesi (G1) `docs/conventions.md` Data rules'daki
  "Yuvarlama" satırına işlenir; AwayFromZero diğer hesaplar için geçerli kalır.
- Domain etkisi: `docs/domain.md` RBAC/persona satırı (Finans planı kurar ve düzenler) ve dağıtım şablonu terimi
  (v1: tek seferlik, N eşit taksit, elle; süresiz aylık B-21) bu kararlarla güncellenir.
- Split: proposed 0004 şablonla plan kurma + 0005 planı düzenleme ve yeniden kurma (15 AC, SIZE eşiğinin üstü);
  kept as one —
  MehmetDurdu25, 2026-12-26, tek yetenek (gelir planı); editör ve toplam kuralı iki parçada aynı, hassas alan
  zinciri bir kez koşsun (0003 emsali).
- **Out of scope:** tahsilat ve kısmi tahsilat (satır bölme, BR-10), karneye ve hedeflere etki, aylık tekrarlı ·
  süresiz şablon ve satırların kendiliğinden uzatılması (BR-11, B-21), iş açılışında şablon sorma, sözleşme tutarının
  değişmesi, planın kaldırılması, sonlu işte plan kurma ya da düzenleme, olay kaydının ekranda gösterimi, Excel içe
  aktarım, e-posta bildirimleri.

## Acceptance criteria

- [ ] AC-1 — Sahip ve Finans plansız AKTİF işte tek seferlik plan kurar: tek satır, seçilen dönemde, sözleşme tutarının
  tamamı, BEKLİYOR; "Gelir planı kurulmadı" notu ve listedeki "plan yok" etiketi kalkar.
- [ ] AC-2 — N eşit taksit: ardışık N ay, ilk dönemden başlar; toplam sözleşme tutarına kuruşu kuruşuna eşittir ve kuruş
  farkı son taksitte toplanır (₺775.000 / 6 → 5 × ₺129.166,66 + ₺129.166,70; ₺285.000 / 3 → 3 × ₺95.000); N = 2 ve
  N = 120 kabul, 1 ve 121 red; sözleşme tutarı N kuruştan azsa "Taksit sayısı bu tutar için çok büyük" ile red
  (₺1 ve N = 100 kabul, N = 101 red); yıl geçişi doğru (Kasım → Aralık → Ocak).
- [ ] AC-3 — Elle: satır ekleme, silme, tutar ve dönem değiştirme ile kurulan plan, toplam eşitse kaydedilir; aynı
  döneme iki satır kabul edilir.
- [ ] AC-4 — Toplam kuralı: toplamı sözleşme tutarından bir kuruş bile farklı olan kayıt (eksik ya da fazla) istemcide
  engellenir ve doğrudan istekte "Satırların toplamı sözleşme tutarından ₺X eksik/fazla" ile reddedilir; plan değişmez.
- [ ] AC-5 — Satır sınırları: ₺0,01 ve 999.999.999.999 tutarlı satır, Ocak 2000 ve başlangıç ayı + 120 ay dönemli satır,
  1 ve 120 satırlı plan kabul edilir; 0, negatif, ikiden fazla ondalıklı ya da sayı olmayan tutar, aralık dışı dönem,
  0 ya da 121 satır alan bazında tek gönderimde reddedilir.
- [ ] AC-6 — Planı düzenleme: elle değişiklik ve şablonu yeniden uygulama (onaylı) sonrası kayıt planın tüm satırlarını
  yeni halle değiştirir; yarıda kalan kayıt eski planı bozmaz; kurulu plan sıfır satıra indirilemez.
- [ ] AC-7 — Olay kaydı: plan kurulması ve her değişiklik aktör, zaman, eski ve yeni satırlarla yazılır; geçmiş dönem
  düzeltmesi Requirement 6'daki tanıma göre işaretlenir (kurulu planda geçmiş döneme dokunan değişiklik işaretli;
  yalnız gelecek dönemlere dokunan değişiklik ve geçmiş dönemli ilk kurulum işaretsiz); kayıtlar değiştirilemez ve silinemez.
- [ ] AC-8 — GECİKTİ: BEKLİYOR satır, döneminin son günü kurumun saat diliminde bugünden önceyse GECİKTİ etiketiyle
  gösterilir; içinde bulunulan ayın satırı ve ayın son günü 23:30 İstanbul'da o ayın satırı GECİKTİ değildir; satırın
  durumu değişmez.
- [ ] AC-9 — Sonlu iş: TAMAMLANDI ve İPTAL işin planı salt okunur, düzenleme düğmesi yok; plansız sonlu işte plan
  kurulamaz; sonlu işe plan yazma isteği ve editör açıkken sonuçlanan işe kayıt "İş sonuçlanmış, değiştirilemez" ile
  reddedilir, plan değişmez.
- [ ] AC-10 — Eşzamanlılık: başka biri planı ya da işi değiştirdikten sonra eski hale dayanan kayıt "Bu iş siz bakarken
  değişti" ile reddedilir; aynı anda iki ilk kurulum isteğinden yalnız biri plan kurar.
- [ ] AC-11 — RBAC: Sahip ve Finans kurar ve düzenler; Satış planı okur, kurma ve düzenleme istekleri reddedilir, plan
  değişmez, düğmeler görünmez; Finans "Tamamlandı" / "İptal et" düğmelerini görmez; Görüntüleyici'nin plan istekleri
  reddedilir.
- [ ] AC-12 — İzolasyon: başka kurumun işinin planını okuma, kurma ve düzenleme istekleri "bulunamadı" döner; kendi
  kurumunun işine başka kurumun işine ait satır ya da plan bilgisi karışmaz.
- [ ] AC-13 — Karneye etki yok: plan kurulması ve düzenlenmesi karne ekranının ve hiçbir toplam göstergenin
  değerlerini değiştirmez.
- [ ] AC-14 — Ekran durumları S-1…S-10 kullanıcı deneyimindeki gibi görünür (S-3 kaydederken düğmeler pasif, S-4 fark
  mesajı ve pasif kaydet); tutarlar Requirement 7'deki gösterim kuralına uyar ve toplam satırı kuruş kaybı olmadan
  gösterilir; 360 px'te yatay kaydırma yoktur; dokunma hedefleri en az 44 px.
- [ ] AC-15 — Demo seed Requirement 15'teki planları kurar; ikinci çalıştırma plan ve satır sayılarını değiştirmez.

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 2 (plan denetimi tur 1 ve 2'de Req. 15, R-08; onaydan sonra spec değişmedi — A-1, A-2 plan değişikliği, davranış aynı) |
| Fix rounds | 3 (fix-1 review r1; fix-2 VERIFY r1; fix-3 review r3) |
| Review findings: real / noise / deferred | 6 / 3 / 6 (review 4 tur + VERIFY 2 tur; ertelenenler B-23…B-27; +1 investigate, fix-3'te ölçüldü, taşma yok) |
| Regressions introduced | 1 (fix-2'nin sütun değişikliği başlığı kaydırdı; review r3 yakaladı, fix-3) |
| Bugs escaped to production | 0 (henüz yayında değil) |
