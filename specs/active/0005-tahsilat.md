# Spec 0005 — Tahsilat: plan satırının tahsil edildi işaretlenmesi ve kısmi tahsilat

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0005-plan.md`
- Self-critique: done

## Intent

Gelir planı kuruldu (spec 0004) ama müşteriden gelen ödeme sistemde yok; hangi satırın tahsil edildiği Excel'de ya da
muhasebe programında izleniyor ve gerçekleşme hiçbir yerden doğmuyor. Bu dilimle Finans ve Sahip, ay boyunca gelen
ödemeyi işin panelinde ilgili plan satırına işler: satır TAHSİL_EDİLDİ olur (tarih zorunlu, not isteğe bağlı); ödeme
satırın bir kısmıysa satır bölünür, tahsil edilen kısım TAHSİL_EDİLDİ olur, kalan aynı dönemde BEKLİYOR satır olarak
kalır ve toplam korunur (BR-10). Başarı: gerçekleşme hiçbir yerden elle girilmez, yalnız tahsilattan doğar (BR-6); planın
toplamı hiçbir yoldan sözleşme tutarından ayrılmaz; hiçbir kurum başka kurumun tahsilatını görmez. Bilinçli olarak
yapılmayanlar: karne ekranı ve hedefler, geciken tahsilatlar listesi, muhasebe mutabakatı, tahakkuk esası (B-1).

Netleştirme kararları (2026-12-26, MehmetDurdu25): S1 tahsilat yalnız işin panelinden işlenir; panel tahsil edilen,
kalan ve geciken toplamlarını gösterir; ayrı geciken tahsilatlar listesi karne dilimine kalır; S2 tahsilat
gerçekleşmeye satırın döneminde yazılır (brief Ekran 3 notu: "Kasım satırı tahsil edildiğinde Kasım'a yazılır"); bu
dilim kuralı ve veriyi kaydeder, hesabı karne yapar; S3 tahsilat tarihi 01.01.2000 ile kurumun saat diliminde bugün
arasındadır, gelecek tarih reddedilir, işin başlangıcından önceki tarih (peşin ödeme) kabul edilir; S4 kısmi tahsilat
tutarı ₺0,01'den başlar ve satır tutarından küçüktür, eşitse tam tahsilattır, satır tutarını aşan tahsilat reddedilir,
"kısmi" durumu yoktur; S5 Sahip ve Finans tahsilatı geri alabilir, satır BEKLİYOR'a döner, bölünmüş satır kalanla
kendiliğinden birleşmez; S6 tahsil edilmiş satırlar plan editöründe salt okunurdur, şablonlar yalnız kalan tutarı
(sözleşme − tahsil edilen) BEKLİYOR satırlara dağıtır, toplam kuralı aynen geçerlidir; S7 TAMAMLANDI işte tahsilat
işlenir ve geri alınır (plan salt okunur kalır), İPTAL işte tahsilat ve geri alma kapalıdır.

Öz eleştiri kararları (2026-12-26, MehmetDurdu25): G1 bölünen satırlarda tahsil edilen kısım üstte, kalan altında;
plan 120 satırdayken kısmi tahsilat reddedilir, tam tahsilat açık; G2 not en çok 500 karakter; G3 geciken satırın
tahsilatı düzeltme sayılmaz, geçmiş dönemli satırda geri alma "geçmiş dönem düzeltmesi"dir; G4 seed her kurumda AKTİF
işin en eski satırını tam, TAMAMLANDI işin satırının yarısını tahsil eder; G5 tasarım mevcut mockup'a eklenen artboard
9–10'dur; G6 tek spec kalır.

## Requirements

1. **Tahsil et.** AKTİF ya da TAMAMLANDI işin panelinde, planın her BEKLİYOR satırında Sahip ve Finans "Tahsil et"
   düğmesini görür. Açılan formda tahsilat tarihi (varsayılan: kurumun saat diliminde bugün), tahsil edilen tutar
   (varsayılan: satır tutarının tamamı) ve isteğe bağlı not girilir; "Tahsilatı kaydet" ile kaydedilir. Tutar satır
   tutarına eşitse satır TAHSİL_EDİLDİ olur; tarih ve not satırda saklanır. "Vazgeç" hiçbir şeyi değiştirmez.
2. **Kısmi tahsilat (BR-10).** Tutar satır tutarından küçükse satır bölünür: tahsil edilen tutarla aynı dönemde
   TAHSİL_EDİLDİ bir satır ve kalan tutarla aynı dönemde BEKLİYOR bir satır olur. Bölme planın toplamını değiştirmez;
   kuruş kaybolmaz (₺95.000 satırda ₺30.000,50 tahsilat → ₺30.000,50 TAHSİL_EDİLDİ + ₺64.999,50 BEKLİYOR). Ayrıca
   "kısmi" durumu yoktur. Kalan satır yeniden kısmi ya da tam tahsil edilebilir.
   Bölünen satırlardan tahsil edilen kısım üstte, kalan hemen altında gösterilir. Plan 120 satırdayken kısmi tahsilat
   "Plan en çok 120 satır olabilir; önce planı düzenleyin" ile reddedilir, hiçbir şey değişmez; tam tahsilat yapılabilir.
3. **Tahsilat kuralları.** Tahsil edilen tutar ₺0,01 ile satır tutarı arasında (sınırlar dahil), en çok iki ondalık
   hanedir; girişte bin ayracı kabul edilir. Satır tutarını aşan, sıfır ya da negatif tutar reddedilir: tek ödemeyle
   birden çok satır kapatılamaz. Tahsilat tarihi 01.01.2000 ile kurumun saat diliminde bugün arasındadır (sınırlar
   dahil); gelecek tarih "Tahsilat tarihi bugünden sonra olamaz" ile reddedilir; işin başlangıcından ya da satırın
   döneminden önceki tarih kabul edilir.
   Not isteğe bağlıdır ve en çok 500 karakterdir; daha uzun not reddedilir.
4. **Geri alma.** TAHSİL_EDİLDİ satırda Sahip ve Finans "Tahsilatı geri al" düğmesini görür; onay ("Tahsilat geri
   alınsın mı?") sonrası satır BEKLİYOR'a döner, tahsilat tarihi ve notu kalkar, tutarı ve dönemi değişmez. Kısmi
   tahsilattan doğmuş satır geri alınınca kalan BEKLİYOR satırla kendiliğinden birleşmez; birleştirmek plan
   editörünün işidir. Tahsilatın tarihi, tutarı ya da notu yerinde değiştirilemez: düzeltme geri alıp yeniden
   işlemektir.
5. **Gerçekleşme (BR-6).** Gerçekleşme yalnız tahsilattan doğar ve tahsil edilen satırın döneminde sayılır (S2);
   hiçbir ekrandan elle girilmez. Bu dilim karneye ve hedeflere bir şey göstermez; kuralı ve veriyi (dönem, tutar,
   tarih) karne spec'i kullanır.
6. **Plan düzenleme ile birlikte (0004'ü değiştirir).** Tahsil edilmiş satırı olan planın editöründe TAHSİL_EDİLDİ
   satırlar salt okunur gösterilir: silinemez, tutarı ve dönemi değişmez. Kalan tutar = sözleşme tutarı − tahsil
   edilen toplamdır; şablonlar (tek seferlik, N eşit taksit) yalnız kalan tutarı BEKLİYOR satırlara dağıtır, "Satırları
   oluştur" ve yeniden uygulama tahsil edilmiş satırlara dokunmaz. N eşit taksitte kesme kuralı (BR-9) ve "Taksit
   sayısı bu tutar için çok büyük" sınırı kalan tutara uygulanır. Toplam kuralı aynen geçerlidir: tüm satırların
   (tahsil edilmiş + BEKLİYOR) toplamı sözleşme tutarına eşit olmalıdır; 120 satır sınırı tüm satırları sayar.
   Tahsil edilmiş satırı değiştiren ya da silen kayıt isteği "Tahsil edilmiş satır değiştirilemez" ile reddedilir,
   plan değişmez. Planın tamamı tahsil edilmişse "Planı düzenle" görünmez.
7. **Sonlu iş.** TAMAMLANDI işte tahsilat işlenir ve geri alınır; plan editörü yine açılmaz (0004 değişmez). İPTAL işte
   "Tahsil et" ve "Tahsilatı geri al" görünmez; doğrudan istek "İş iptal edilmiş, tahsilat işlenemez" ile reddedilir.
   Form açıkken iş iptal edilirse kayıt aynı mesajla reddedilir. İPTAL işin daha önce tahsil edilmiş satırları
   TAHSİL_EDİLDİ olarak salt okunur görünür.
8. **Gösterim.** Panelde planın satırları dönem, planlanan tutar, durum (BEKLİYOR / GECİKTİ etiketi / TAHSİL EDİLDİ) ve
   tahsilat tarihiyle ("02.11.2026") görünür; notu olan satırda not okunabilir. Planın altında üç toplam görünür:
   "Tahsil edilen", "Geciken" (GECİKTİ etiketli satırların toplamı) ve "Kalan" (BEKLİYOR satırların toplamı, geciken
   dahil); tahsil edilen + kalan = sözleşme tutarı. GECİKTİ kuralı 0004'teki gibidir (BR-5); TAHSİL_EDİLDİ satır hiçbir
   zaman GECİKTİ değildir. Tutar gösterimi 0004 Requirement 7'deki gibidir. Ekran her açılışta güncel veriyi gösterir.
9. **Olay kaydı.** Her tahsilat (satır, dönem, tutar, tarih, not, bölündüyse kalan satır) ve her geri alma kimin
   yaptığı ve ne zaman yapıldığıyla kalıcı olarak kaydedilir. Kayıtlar değiştirilmez ve silinmez (BR-8).
   Geciken (geçmiş dönemli) satırı tahsil etmek normal akıştır, düzeltme sayılmaz. Dönemi geçmiş döneme (kurumun saat
   diliminde içinde bulunulan aydan önceki ay) düşen satırda geri alma, kapanmış bir ayın gerçekleşmesini düşürdüğü için
   "geçmiş dönem düzeltmesi" olarak ayrıca, etkilenen dönemle işaretlenir (BR-12).
   Kaydın ekranda gösterimi bu dilimde yoktur.
10. **Eşzamanlılık.** Kullanıcı formdayken satır, plan ya da iş başka biri tarafından değiştirildiyse (aynı satırın
    tahsil edilmesi, planın düzenlenmesi, işin iptali) kayıt reddedilir ("Bu iş siz bakarken değişti"), hiçbir şey
    değişmez ve kullanıcı güncel hali görür. Aynı satıra aynı anda gelen iki tahsilattan yalnız biri işlenir.
11. **Roller (RBAC).** Sahip ve Finans: tahsilat işler ve geri alır. Satış: tahsilat durumlarını, tarihlerini, notları
    ve toplamları okur; düğmeleri görmez, doğrudan istekleri "yetkiniz yok" ile reddedilir ve hiçbir şey değişmez.
    Görüntüleyici: İş ve Gelir Planı ekranına erişemez (0003), tahsilat isteklerinin hepsi reddedilir.
12. **Kiracı izolasyonu.** Başka kurumun işinin satırına tahsilat işlenmek ya da geri alınmak istendiğinde "bulunamadı"
    döner; varlığı anlaşılmaz. Bir işin satırı başka bir işin adresiyle tahsil edilemez.
13. **Doğrulama.** Geçersiz girdiler (tutar, tarih, not) alan bazında, tek gönderimde, alanın altında mesajla
    reddedilir; hiçbir şey değişmez.
14. **Demo verisi.**
    Demo seed her kurumda: tekliften açılmış AKTİF işin (3 eşit taksitli plan) en eski satırını tam tahsil eder;
    TAMAMLANDI işin (tek seferlik plan) tek satırının yarısını tahsil eder, satır bölünür (kuruşlu yarıda fazla kuruş
    kalan satırda kalır). Tahsilat tarihi satırın döneminin son günü ile seed günü arasında bir gündür ve gelecekte
    değildir. Daha önce (0004 ile) seed edilmiş bir veritabanında da aynı tahsilatlar eklenir; satırı zaten tahsilatlı
    işe dokunulmaz. Tekrar çalıştırmak tahsilatları ve satırları çoğaltmaz.

## User experience

- **Flow:**
  - İş ve Gelir Planı → planlı AKTİF ya da TAMAMLANDI iş → panelde BEKLİYOR satırda "Tahsil et" (Sahip, Finans) →
    form: tarih (bugün), tutar (satırın tamamı), not → "Tahsilatı kaydet" → satır TAHSİL EDİLDİ (tarihle) ya da kısmi
    tutarda iki satır; toplamlar güncellenir.
  - TAHSİL EDİLDİ satırda "Tahsilatı geri al" → onay → satır BEKLİYOR.
  - Tahsil edilmiş satırı olan AKTİF iş → "Planı düzenle" → tahsil edilmiş satırlar kilitli, şablon kalan tutarı
    dağıtır → "Planı kaydet".
  - Satış, ya da İPTAL iş: tahsilat durumları salt okunur.
- **States:**
  - S-1 Tahsilatlı plan paneli: satırlarda BEKLİYOR / GECİKTİ / TAHSİL EDİLDİ ve tahsilat tarihi; "Tahsil edilen ·
    Geciken · Kalan" toplamları; satır düğmeleri — artboard "9 · Tahsilat (0005)"
  - S-2 Tahsilat formu: tarih, tutar, not; kaydederken düğmeler pasif — artboard "9"
  - S-3 Kısmi tahsilat sonucu: bölünmüş iki satır — artboard "9"
  - S-4 Alan hataları: gelecek tarih, satır tutarını aşan / sıfır / sayı olmayan tutar, uzun not — artboard "10"
  - S-5 Geri alma onayı — artboard "10"
  - S-6 Editörde tahsil edilmiş satırlar kilitli; şablon kalan tutarı dağıtır; kalan tutar gösterilir — artboard "10"
  - S-7 Çakışma: "Bu iş siz bakarken değişti" + "Güncel hali göster" — artboard "10"
  - S-8 Salt okunur tahsilat (Satış; İPTAL iş) — artboard "10"
  - S-9 Yetki reddi: "Bu işlem için yetkiniz yok. Tahsilat işlenmedi." — artboard "10"
  - S-10 Form açıkken iş iptal edilmiş: "İş iptal edilmiş, tahsilat işlenemez" — artboard "10"
  - Liste ve panelin yükleniyor, yüklenemedi, boş ve erişim yok durumları 0003'teki gibidir; plan durumları 0004'teki
    gibidir.
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/AfmjA9UW1yHJPABNdvkbG7 , sabit sürüm
  `1798306896-fa4a` (2026-12-26, "spec 0005 mockup v1"), artboard 9–10. Mockup'ın sonraki sürümleri bu spec'i
  değiştirmez; tasarım değişikliği spec değişikliğidir (R-08). Kaynak: brief Ekran 3 ve Akış B
  (`docs/brief/sirket-karnesi-domain-brief-v2.pdf`, s. 3–4).
- **Accessibility:** Form klavyeyle kullanılabilir (tarih → tutar → not → kaydet), alanların görünür etiketi var;
  satır düğmelerinin erişilebilir adı satırı söyler ("Ekim 2026 satırını tahsil et"); hatalar alanla ilişkilendirilir;
  durum etiketleri metin taşır; toplamlar güncellenince ekran okuyucuya duyurulur; odak görünürdür, form ve onay
  kapanınca tetikleyen düğmeye ya da satıra döner; metin kontrastı en az 4.5:1; dokunma hedefleri en az 44 px; onay
  penceresi klavyeyle kapatılabilir.
- **Cihaz:** Masaüstü önceliklidir; 360 px'te yatay kaydırma olmadan okunur ve işlenir.

## Constraints & out of scope

- Sensitive area: Para
- Sensitive area: Tenant izolasyonu ve RBAC
- Performans: bir planda en çok 120 satır; panel sayfalamasız açılır.
- Split: proposed 0005 tahsil et ve geri al + 0006 kısmi tahsilat ve plan editörü etkileşimi (13 AC, SIZE eşiğinin
  üstü); kept as one — MehmetDurdu25, 2026-12-26, tek yetenek (tahsilat), hassas alan zinciri bir kez koşsun (0003,
  0004 emsali).
- Domain etkisi: `docs/domain.md` Gerçekleşme terimi (satırın döneminde sayılır, S2) ve BR-10 bu kararlarla netleşir;
  `docs/security.md` Finans hücresi zaten "tahsilat işler" der.
- **Out of scope:** karne ekranı, hedefler ve gerçekleşmenin hesaplanıp gösterilmesi; geciken tahsilatlar listesi ve
  hatırlatma; tek ödemeyle birden çok satırı kapatma; satır tutarını aşan (fazla) tahsilat ve avans bakiyesi;
  tahsilatın yerinde düzenlenmesi; bölünen satırların kendiliğinden birleşmesi; İPTAL işte tahsilat; tahakkuk esası
  (B-1); muhasebe mutabakatı ve içe aktarım; olay kaydının ekranda gösterimi; e-posta bildirimleri.

## Acceptance criteria

- [ ] AC-1 — Sahip ve Finans AKTİF ve TAMAMLANDI işin BEKLİYOR satırını tam tutarla tahsil eder: satır TAHSİL_EDİLDİ
  olur, tarih ve not saklanır ve panelde görünür; varsayılan tarih kurumun saat diliminde bugündür.
- [ ] AC-2 — Kısmi tahsilat satırı böler: ₺95.000 satırda ₺30.000,50 → ₺30.000,50 TAHSİL_EDİLDİ + ₺64.999,50 BEKLİYOR,
  ikisi de aynı dönemde; planın toplamı değişmez; kalan satır yeniden kısmi ve tam tahsil edilebilir; ₺0,01 ve
  satır tutarı − ₺0,01 kısmi tutarı kabul edilir; tahsil edilen kısım üstte, kalan altında gösterilir; plan 120
  satırdayken kısmi tahsilat reddedilir, tam tahsilat kabul edilir.
- [ ] AC-3 — Tahsilat sınırları: satır tutarını aşan, sıfır, negatif, ikiden fazla ondalıklı ya da sayı olmayan tutar;
  bugünden sonraki tarih (kurumun saat diliminde yarın; 23:30 İstanbul'da bugün kabul) ve 01.01.2000'den önceki tarih
  ve 500 karakterden uzun not alan bazında tek gönderimde reddedilir, hiçbir şey değişmez; 500 karakterlik not,
  01.01.2000 ve bugün kabul edilir; işin başlangıcından önceki tarih kabul edilir.
- [ ] AC-4 — Geri alma: TAHSİL_EDİLDİ satır onayla BEKLİYOR'a döner, tarih ve not kalkar, tutar ve dönem aynı kalır;
  kısmi tahsilattan doğmuş satır geri alınınca kalan satırla birleşmez; BEKLİYOR satırı geri alma isteği reddedilir.
- [ ] AC-5 — Plan editörü: tahsil edilmiş satırlar salt okunur; şablonlar yalnız kalan tutarı BEKLİYOR satırlara dağıtır
  (sözleşme ₺285.000, ₺95.000 tahsil edilmiş, 3 eşit taksit → 2 × ₺63.333,33 + ₺63.333,34); toplam
  kuralı tüm satırlara uygulanır; tahsil edilmiş satırı değiştiren ya da silen kayıt "Tahsil edilmiş satır
  değiştirilemez" ile reddedilir, plan değişmez; tamamı tahsil edilmiş planda "Planı düzenle" görünmez.
- [ ] AC-6 — Toplamlar: panelde Tahsil edilen, Geciken ve Kalan doğru ve kuruş kaybı olmadan gösterilir; tahsil edilen
  + kalan = sözleşme tutarı; TAHSİL_EDİLDİ satır GECİKTİ etiketi almaz.
- [ ] AC-7 — Sonlu iş: TAMAMLANDI işte tahsilat ve geri alma çalışır, plan editörü açılmaz; İPTAL işte düğmeler görünmez,
  doğrudan istekler ve form açıkken iptal edilen işe kayıt "İş iptal edilmiş, tahsilat işlenemez" ile reddedilir.
- [ ] AC-8 — Olay kaydı: her tahsilat ve geri alma aktör, zaman, satır, dönem, tutar, tarih, not (ve bölmede kalan
  satır) ile yazılır; geçmiş dönemli satırda geri alma "geçmiş dönem düzeltmesi" olarak
  işaretlenir, geciken satırın tahsilatı işaretlenmez; kayıtlar değiştirilemez ve silinemez.
- [ ] AC-9 — Eşzamanlılık: başka biri satırı, planı ya da işi değiştirdikten sonra eski hale dayanan tahsilat ya da geri
  alma "Bu iş siz bakarken değişti" ile reddedilir; aynı satıra aynı anda iki tahsilattan yalnız biri işlenir ve
  toplam korunur.
- [ ] AC-10 — RBAC: Sahip ve Finans tahsilat işler ve geri alır; Satış tahsilatları okur, istekleri reddedilir ve
  düğmeleri görmez; Görüntüleyici'nin tahsilat istekleri reddedilir.
- [ ] AC-11 — İzolasyon: başka kurumun işinin satırına tahsilat ve geri alma istekleri "bulunamadı" döner; bir işin
  satırı başka işin adresiyle tahsil edilemez.
- [ ] AC-12 — Ekran durumları S-1…S-10 kullanıcı deneyimindeki gibi görünür (S-2 kaydederken düğmeler pasif); 360 px'te
  yatay kaydırma yoktur; dokunma hedefleri en az 44 px; form ve onay kapanınca odak geri döner.
- [ ] AC-13 — Demo seed Requirement 14'teki tahsilatları kurar; ikinci çalıştırma tahsilat ve satır sayılarını
  değiştirmez.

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
