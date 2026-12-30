# Spec 0007 — Giderler ve karne: gider ekranı, bu ay gelir − gider, gider dağılımı

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0007-plan.md`
- Self-critique: done

## Intent

Gelir zinciri, hedefler ve geciken tahsilat sistemde (spec 0004–0006), ama Finans/Operasyon giderleri hâlâ Excel'de
tutuyor; karnenin "Bu ay gelir − gider" kartı ve gider dağılımı "Giderler sonraki sürümde" diyor (0006, G5). Bu dilimle
Sahip ve Finans, Giderler ekranında kurumun tanımladığı kategorilerle tek seferlik gider kaydı girer, düzeltir ve siler;
karnenin "Bu ay gelir − gider" kartı bu ay tahsil edilen geliri bu ayın giderleriyle karşılaştırır, gider dağılımı bu
ayın giderlerini kategoriye göre gösterir. Başarı: GM karneyi açtığında bu ayın gelirini, giderini, farkını ve giderin
nereye gittiğini görür; gelir zincirden akar, gider bir kez girilir, çift giriş yoktur. Bilinçli olarak yapılmayanlar:
tekrarlı gider, aylık öneri ve tek tıkla onay, ileri projeksiyon (BR-14 — ayrı spec), gider içe aktarımı (Excel dilimi),
muhasebe/KDV ayrımı (BR-13), ay kapanışı kilidi (B-2), karne önbelleği (B-34).

Netleştirme kararları (2026-12-28, MehmetDurdu25): S1 kartın geliri, dönemi içinde bulunulan ay olan TAHSİL_EDİLDİ
satırların toplamıdır (0006 Hedef → Gerçekleşen ile aynı tanım, nakit esası BR-6); gideri, tarihi içinde bulunulan ay
olan giderlerin toplamıdır (ay kurumun saat diliminde); kart gelir, gider ve farkı gösterir, eksi fark eksi işaretiyle
ve renge ek olarak "zarar" metniyle görünür; S2 bölündü: tekrarlı gider, öneri/onay ve projeksiyon ayrı spec'tir, bu
spec tek seferlik gider, kategoriler ve karne bölümleridir; S3 kategoriler Giderler ekranında yönetilir: Sahip ve Finans
ekler ve yeniden adlandırır, yalnız hiç kullanılmamış kategori silinir; ad kurum içinde benzersiz, en çok 40 karakter;
seed her kuruma Kira, Maaş, Yazılım, Pazarlama, Ofis, Diğer kurar; S4 Sahip ve Finans gideri düzenler ve siler; her
ekleme, değişiklik ve silme kim, ne zaman, eski ve yeni değerle olay kaydına yazılır; biten bir aya dokunan değişiklik ya
da silme "geçmiş dönem düzeltmesi"dir, biten aya ilk giriş değildir (BR-12 emsali); S5 tutar ₺0,01 ile
₺999.999.999.999,99 arasında, en çok iki ondalık, bin ayracı kabul edilir; tarih 01.01.2000 ile kurumun bugünü arasında;
kategori zorunlu; açıklama zorunlu, en çok 200 karakter; hatalar alan bazında tek gönderimde; S6 Giderler ekranı ay
seçicili (varsayılan içinde bulunulan ay) liste, ayın toplamı ve kategori filtresidir; karnenin gider dağılımı bu dilime
girer; tasarım mockup'a eklenen artboard 13–14; S7 RBAC matrisine uyulur: Giderler ekranı Sahip ve Finans'a açıktır,
Satış ve Görüntüleyici görmez; dört rol karnede kartı ve dağılımı okur.

Öz eleştiri kararları (2026-12-28, MehmetDurdu25): G1 dağılım tutara göre azalan, eşitse ada göre; pay tam sayıya
aşağı yuvarlanır, %1'in altı "<%1"; G2 tarihi değişen giderde eski ya da yeni ay bitmişse düzeltmedir, biten aya dokunan
düzenleme ve silmede engellemeyen uyarı görünür; G3 silme kalıcıdır, gider tarihçesi bu dilimde ekranda gösterilmez; G4
kategori adı kırpılır, 1–40 karakter, Türkçe kurala göre büyük/küçük harf duyarsız benzersiz, kurum başına en çok 50,
kategori değişiklikleri olay kaydına yazılır; G5 liste en yeni tarih üstte, sayfasız, ay seçici Ocak 2000 – içinde
bulunulan ay; G6 değişmiş ya da silinmiş gidere yazma reddedilir, kategori silme ile o kategoriye ekleme yarışında
yalnız biri başarılı olur; G7 artı fark "+" etiketsiz, ₺0 işaretsiz, eksi fark "−" + "zarar"; İPTAL işin tahsil
edilmiş satırları gelire sayılır; "Giderler →" bağlantısı yalnız Sahip ve Finans'a; G8 seed Requirement 15'teki gibi;
G9 tek spec kalır.

## Requirements

1. **Giderler ekranı.** Sahip ve Finans menüde "Giderler"i görür. Ekran bir ayın giderlerini listeler; ay seçici önceki
   ve sonraki aya geçer, varsayılan kurumun saat diliminde içinde bulunulan aydır. Her satırda tarih, kategori, açıklama
   ve tutar; listenin altında ayın toplamı ve gider sayısı ("Aralık 2026 toplamı · 5 gider").
   Liste en yeni tarih üstte sıralanır; aynı tarihte son eklenen üsttedir. Sayfalama yoktur, ayın bütün giderleri
   listelenir. Ay seçici Ocak 2000 ile içinde bulunulan ay arasında gezer; gelecek ay seçilemez (G5).
2. **Kategori filtresi.** Kategori seçilince liste ve toplam yalnız o kategorinin giderleridir ("Aralık 2026 · Maaş
   toplamı"); "Tümü" filtreyi kaldırır.
3. **Gider ekleme ve düzenleme.** "+ Gider ekle" formu açar: tarih (varsayılan kurumun bugünü), kategori, açıklama, tutar;
   "Kaydet" gideri kaydeder, liste ve toplam güncellenir; "Vazgeç" hiçbir şeyi değiştirmez. "Düzenle" aynı formu dolu açar;
   değer değişmeden kaydetmek kayıt ve olay oluşturmaz.
4. **Gider kuralları.** Tutar ₺0,01 ile ₺999.999.999.999,99 arasındadır (sınırlar dahil), en çok iki ondalık hanedir;
   girişte bin ayracı kabul edilir. Tarih 01.01.2000 ile kurumun bugünü arasındadır (sınırlar dahil). Kategori kurumun
   kategorilerinden biridir ve zorunludur. Açıklama zorunludur, baştaki ve sondaki boşluk kırpılır, en çok 200
   karakterdir. Geçersiz alanlar alan bazında, tek gönderimde, alanın altında mesajla reddedilir; hiçbir şey kaydedilmez.
5. **Silme.** "Sil" onay ister ("Bu gider silinsin mi?" + tarih, kategori, açıklama, tutar); onaylanınca gider listeden ve
   tüm hesaplardan çıkar. Silme kalıcıdır, geri alınmaz; eski değerler olay kaydında kalır. Giderin tarihçesi bu dilimde
   ekranda gösterilmez (G3).
6. **Olay kaydı ve geçmiş dönem düzeltmesi (BR-12).** Her gider ekleme, değişiklik ve silme kimin yaptığı, ne zaman
   yapıldığı, eski ve yeni değerle (tarih, kategori, açıklama, tutar) kalıcı olarak kaydedilir; kayıtlar değiştirilmez ve
   silinmez. Biten bir aya (kurumun saat diliminde içinde bulunulan aydan önceki) dokunan değişiklik ya da silme "geçmiş
   dönem düzeltmesi" olarak, etkilenen ayla ayrıca işaretlenir; biten aya ilk giriş işaretlenmez.
   Tarihi değişen gider iki ayı etkiler: eski ya da yeni tarihin ayı bitmişse değişiklik düzeltmedir ve etkilenen her
   biten ayla işaretlenir. Biten aya dokunan düzenlemede ve silmede, kaydetmeden önce "Kapanmış ayı değiştirir · geçmiş
   dönem düzeltmesi olarak kaydedilir" uyarısı görünür; uyarı engellemez (G2).
7. **Kategoriler.** Giderler ekranındaki "Kategoriler" penceresi kurumun kategorilerini ve her birinin kaç giderde
   kullanıldığını gösterir. Sahip ve Finans kategori ekler ve yeniden adlandırır; yeni ad o kategorinin geçmiş giderlerinde
   de görünür. Hiç giderde kullanılmamış kategori silinir; kullanılmış kategoride "Sil" yoktur ve silme isteği reddedilir.
   Adın baştaki ve sondaki boşluğu kırpılır; ad 1–40 karakterdir ve kurum içinde benzersizdir: karşılaştırma büyük/küçük
   harf duyarsızdır ve Türkçe kurala uyar ("kira" = "Kira", "İ" = "i"); aynı ad "Bu adla bir kategori zaten var" ile
   reddedilir. Kurum başına en çok 50 kategori olur. Kategori ekleme, yeniden adlandırma ve silme olay kaydına yazılır
   (kim, ne zaman, eski ve yeni ad); tutar değişmediği için geçmiş dönem düzeltmesi değildir (G4).
8. **Karne: Bu ay gelir − gider kartı.** Kart kurumun saat diliminde içinde bulunulan ayı gösterir (başlık "BU AY GELİR −
   GİDER · ARALIK"): fark (gelir − gider), altında gelir ve gider. Gelir, dönemi bu ay olan TAHSİL_EDİLDİ gelir planı
   satırlarının toplamıdır (satırın döneminde sayılır, tahsilat tarihinde değil — 0005, S2); gider, tarihi bu ay olan
   giderlerin toplamıdır. Gelir elle girilmez. İPTAL edilmiş işin daha önce tahsil edilmiş satırları da gelire sayılır
   (0006, G2). Artı fark "+" işaretiyle ve etiketsiz, ₺0 işaretsiz, eksi fark "−" işareti, renk ve "zarar" etiketiyle
   görünür. Bu ay gider yoksa gider ₺0'dır ve "Bu ay gider girilmemiş" yazar (G7).
9. **Karne: Gider dağılımı.** Bölüm ("GİDER DAĞILIMI — ARALIK") içinde bulunulan ayın giderlerini kategoriye göre toplar:
   her kategori için tutar, pay ve oranlı çubuk; altında toplam (karttaki gider ile aynı). Bu ay gider yoksa "Aralık'ta
   gider yok" görünür. Kategoriler tutara göre büyükten küçüğe, eşitse ada göre sıralanır. Pay (kategori ÷ ayın gideri) tam
   sayıya aşağı yuvarlanır (₺4.250,50 / ₺168.430,50 = %2,5 → "%2"); %1'in altı "<%1" yazılır; payların toplamı %100'e
   tamamlanmaz. Bölümdeki "Giderler →" bağlantısını yalnız Sahip ve Finans görür (G1, G7).
10. **Karnenin diğer bölümleri.** Hedef → Gerçekleşen, açık teklif hattı ve geciken tahsilat kartları 0002 ve 0006'daki
    gibidir. Aylık hedef vs gerçekleşme grafiği ve geciken tahsilatlar listesi 0006'daki boş durumu korur.
11. **Güncellik.** Karne ve Giderler ekranı her açılışta güncel veriyi gösterir: bir gider ekleme, değişiklik ya da silme,
    tahsilat ya da geri alma karnenin bir sonraki açılışında görünür. Tutar gösterimi 0004 Requirement 7'deki gibidir.
12. **Eşzamanlılık.** Kullanıcı bir gideri düzenlerken ya da silerken o gider başka biri tarafından değiştirildiyse
    işlem "Bu gider siz bakarken değişti" ile, silindiyse "Bu gider silinmiş" ile reddedilir; hiçbir şey değişmez ve
    kullanıcı güncel listeyi görür. Kategori silinirken aynı kategoriye gider eklenirse yalnız biri başarılı olur: silme
    reddedilir ya da ekleme "Kategori bulunamadı" alır; kullanılan kategori hiçbir yoldan silinmez (G6).
13. **Roller (RBAC).** Sahip ve Finans: Giderler ekranını görür, gider ve kategori yazar. Satış ve Görüntüleyici: menüde
    "Giderler" yoktur; ekranın adresine gidenler "Bu sayfaya erişiminiz yok" görür; gider ve kategori okuma ve yazma
    istekleri "yetkiniz yok" ile reddedilir, hiçbir şey değişmez. Dört rol de karnede gelir − gider kartını ve gider
    dağılımını okur.
14. **Kiracı izolasyonu.** Giderler, kategoriler, kart ve dağılım yalnız kullanıcının kendi kurumunun verisinden oluşur;
    başka kurumun gideri ya da kategorisi istendiğinde "bulunamadı" döner, varlığı anlaşılmaz; başka kurumun kategorisiyle
    gider kaydedilemez.
15. **Demo verisi (G8).** Demo seed her kuruma Kira, Maaş, Yazılım, Pazarlama, Ofis, Diğer kategorilerini kurar.
    Boreas'ta seed gününün ayı ve önceki iki ay için ayın 1'inde Kira ₺35.000, 5'inde Maaş ₺120.000, 20'sinde Yazılım
    ₺4.250,50 (seed gününden sonraki tarihler kurulmaz); seed gününün ayına ayrıca seed günü tarihli Pazarlama ₺8.000 ve
    Ofis ₺1.180. Ege'de aynı üç ay için ayın 1'inde Kira ₺22.000, 5'inde Maaş ₺65.000. Her kurumda biten bir ayın bir
    gideri bir kez değiştirilir (Boreas: Yazılım ₺4.250,50 → ₺3.900; Ege: Kira ₺22.000 → ₺23.500), bu değişiklik "geçmiş
    dönem düzeltmesi" olarak kaydedilir. Daha önce (0006 ile) seed edilmiş bir veritabanına da eklenir; kategorisi ya da
    gideri olan kuruma dokunulmaz. Tekrar çalıştırmak kategori, gider ve olayları çoğaltmaz.

## User experience

- **Flow:**
  - Sahip/Finans: menü → Giderler → ay (varsayılan bu ay) → "+ Gider ekle" → tarih, kategori, açıklama, tutar →
    "Kaydet" → liste ve ayın toplamı güncellenir.
  - Sahip/Finans: satırda "Düzenle" → form dolu açılır → "Kaydet"; satırda "Sil" → onay → "Sil".
  - Sahip/Finans: "Kategoriler" → ekle, yeniden adlandır, kullanılmayanı sil → "Kapat".
  - Herkes: Karne → "Bu ay gelir − gider" kartı ve gider dağılımı.
- **States:**
  - S-1 Giderler listesi: ay seçici, kategori filtresi, satırlar, ayın toplamı ve gider sayısı — artboard "13 · Giderler (0007)"
  - S-2 Boş ay: "<Ay> <yıl>'da gider yok." + "+ Gider ekle" — artboard "13"
  - S-3 Gider formu (ekle / düzenle); kaydederken düğmeler ve alanlar pasif — artboard "13"
  - S-4 Alan hataları: kategori yok, açıklama boş ya da uzun, tutar ≤ ₺0, ikiden fazla ondalık, sayı olmayan, üst sınırı
    aşan; tarih bugünden sonra ya da 01.01.2000'den önce — artboard "13"
  - S-5 Silme onayı; biten aya dokunan silmede "geçmiş dönem düzeltmesi" uyarısı — artboard "13"
  - S-6 Kategoriler penceresi: kullanım sayısı, ekle, yeniden adlandır, kullanılmayanda sil, aynı ad hatası — artboard "13"
  - S-7 Çakışma: "Bu gider siz bakarken değişti" + "Güncel hali göster" — artboard "13"
  - S-8 Erişim yok (Satış, Görüntüleyici): "Bu sayfaya erişiminiz yok" + "Karneye dön" — artboard "13"
  - S-9 Dolu karne: gelir − gider kartı (eksi fark, "zarar") ve gider dağılımı — artboard "14 · Karne: gelir − gider ve
    gider dağılımı (0007)"
  - S-10 Kart: fark artı ya da ₺0 — artboard "14"
  - S-11 Kart: bu ay gider yok; gelir ve gider yok — artboard "14"
  - S-12 Boş gider dağılımı — artboard "14"
  - Giderler ekranının yükleniyor ve yüklenemedi durumları, karnenin yükleniyor ve yüklenemedi durumları 0001 ve 0003'teki
    gibidir.
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/AfmjA9UW1yHJPABNdvkbG7 , sabit sürüm
  `1798481605-dd29` (2026-12-28, "spec 0007 mockup v1"), artboard 13–14; karnenin genel düzeni 0001 mockup'ındadır
  (https://claude.ai/artifact/MqbzJvMxh2V4XqZZCf2o5c , `1797758428-2130`), kartların 0006 hali artboard 12'dedir. Mockup'ın
  sonraki sürümleri bu spec'i değiştirmez; tasarım değişikliği spec değişikliğidir (R-08). Kaynak: brief Akış B, Akış D,
  Ekran 1 ve §5 ("Giderler ekranı tablo+form düzeyinde basittir") (`docs/brief/sirket-karnesi-domain-brief-v2.pdf`, s. 3).
- **Accessibility:** Giderler ekranı klavyeyle kullanılabilir (Tab sırası görsel düzeni izler: "Kategoriler" →
  "+ Gider ekle" → ay seçici → filtre → satır düğmeleri);
  form alanlarının görünür etiketi vardır, hatalar alanla ilişkilendirilir; satır düğmelerinin adı gideri söyler
  ("Ofis kirası giderini düzenle"); pencereler (form, silme onayı, kategoriler) klavyeyle kapanır ve odak açan düğmeye
  döner; eksi fark yalnız renkle değil "zarar" metniyle ve eksi işaretiyle verilir; dağılım çubukları süstür, tutar ve pay
  metinle okunur; metin kontrastı en az 4.5:1; dokunma hedefleri en az 44 px.
- **Cihaz:** Giderler ekranı masaüstü önceliklidir, 360 px'te yatay kaydırma olmadan kullanılır (tablo kutusunda
  kayabilir). Karne 360 px'ten itibaren yatay kaydırma olmadan okunur (0001 Requirement 9); kartlar ve dağılım alt alta.

## Constraints & out of scope

- Sensitive area: Para
- Sensitive area: Tenant izolasyonu ve RBAC
- Performans: karne soğuk açılışta < 2 sn (brief §7, kurum başına ≤10 kullanıcı); önbellek yok (B-34).
- Split: proposed 0007 Giderler ekranı + 0008 karne bölümleri (13 AC, üç yetenek, SIZE eşiğinin üstü); kept as one —
  MehmetDurdu25, 2026-12-28, kartsız gider ekranının karnede görünür faydası yok; hassas alan zinciri bir kez koşsun
  (0006 G7 emsali) (G9). Tekrarlı gider S2 ile ayrı spec'e bölündü.
- Domain etkisi: `docs/domain.md` Gider terimi ve BR-12 bu kararlarla netleşir (tek seferlik gider kuralları, kategori
  kuralları, giderde geçmiş dönem düzeltmesi); BR-14 (tekrarlı gider) ayrı spec'e kalır; `docs/security.md` RBAC matrisi
  değişmez.
- **Out of scope:** tekrarlı gider, aylık öneri ve tek tıkla onay, ileri projeksiyon (BR-14 — ayrı spec); giderlerin
  Excel'den içe aktarımı; gelecek tarihli gider; aylık hedef vs gerçekleşme grafiği; geciken tahsilatlar listesi; karne
  önbelleği (B-34); ay kapanışı kilidi (B-2); muhasebe, fatura ve KDV ayrımı; çoklu para birimi; gidere belge/fiş eki;
  kategori hiyerarşisi ya da bütçe; e-posta özeti.

## Acceptance criteria

- [ ] AC-1 — Sahip ve Finans Giderler ekranında içinde bulunulan aya gider ekler; liste, ayın toplamı ve gider sayısı
  doğru görünür; ay seçiciyle önceki aylar açılır; kategori filtresi listeyi ve toplamı o kategoriye daraltır; "Vazgeç"
  hiçbir şeyi değiştirmez.
- [ ] AC-2 — Gider sınırları: ₺0,01 ve ₺999.999.999.999,99 kabul edilir; ₺0, negatif, üst sınırı aşan, ikiden fazla
  ondalıklı ve sayı olmayan tutar; bugünden sonraki ve 01.01.2000'den önceki tarih; kategorisiz, boş ya da 200 karakteri
  aşan açıklama alan bazında tek gönderimde reddedilir ve hiçbir şey kaydedilmez; bin ayracı kabul edilir; 01.01.2000 ve
  kurumun bugünü kabul edilir.
- [ ] AC-3 — Düzenleme ve silme: düzenlenen gider yeni değerleriyle, silinen gider hiçbir listede, toplamda, kartta ya da
  dağılımda görünmez; değişmeden kaydetmek olay yazmaz; silme onaysız olmaz.
- [ ] AC-4 — Olay kaydı (BR-12): her ekleme, değişiklik ve silme kim, ne zaman, eski ve yeni değerle kaydedilir; kayıtlar
  değiştirilemez ve silinemez; biten aya dokunan değişiklik ve silme etkilenen ayla "geçmiş dönem düzeltmesi" olarak
  işaretlenir, biten aya ilk giriş ve içinde bulunulan ayın değişikliği işaretlenmez.
- [ ] AC-5 — Kategoriler: ekleme ve yeniden adlandırma çalışır, yeni ad geçmiş giderlerde de görünür; aynı ad reddedilir;
  40 karakteri aşan ad reddedilir; kullanılmamış kategori silinir; kullanılmış kategoride "Sil" yoktur ve silme isteği
  reddedilir, hiçbir şey değişmez.
- [ ] AC-6 — Gelir − gider kartı: geliri (dönemi bu ay olan tahsil edilmiş satırlar; başka dönemin tahsilatı sayılmaz),
  gideri (tarihi bu ay olan giderler; önceki ayın son günü ve sonraki ay sayılmaz, ay sınırı kurumun saat diliminde) ve
  farkı kuruş kaybı olmadan gösterir; eksi, artı, ₺0 ve gider yok durumları Requirement 8'deki gibidir.
- [ ] AC-7 — Gider dağılımı: bu ayın giderlerini kategoriye göre doğru toplar, toplamı karttaki gidere eşittir; sıralama
  ve pay Requirement 9'daki gibidir; gider yoksa "Aralık'ta gider yok".
- [ ] AC-8 — Karnenin diğer kartları ve boş bölümleri Requirement 10'daki gibi kalır.
- [ ] AC-9 — Eşzamanlılık Requirement 12'deki gibidir; aynı anda gelen iki çakışan yazmadan yalnız biri işlenir, toplamlar
  tutarlı kalır.
- [ ] AC-10 — RBAC: Sahip ve Finans Giderler ekranını görür ve yazar; Satış ve Görüntüleyici menüde "Giderler"i görmez,
  adreste "Bu sayfaya erişiminiz yok" görür, gider ve kategori okuma ve yazma istekleri reddedilir ve hiçbir şey değişmez;
  dört rol karnede kartı ve dağılımı okur.
- [ ] AC-11 — İzolasyon: başka kurumun giderine ve kategorisine okuma, yazma ve silme "bulunamadı" döner; başka kurumun
  kategorisiyle gider kaydedilemez; kart ve dağılım başka kurumun giderini ya da tahsilatını içermez.
- [ ] AC-12 — Ekran durumları S-1…S-12 kullanıcı deneyimindeki gibi görünür (S-3 kaydederken pasif); Giderler ekranı ve
  karne 360 px'te yatay kaydırma olmadan kullanılır; dokunma hedefleri en az 44 px; klavye yolu ve odak dönüşü
  Accessibility'deki gibidir.
- [ ] AC-13 — Demo seed Requirement 15'teki kategori ve giderleri kurar; ikinci çalıştırma kategori, gider ve olay
  sayılarını değiştirmez; daha önce seed edilmiş veritabanına da eklenir.

## Definition of Done
- [ ] Every acceptance criterion mapped to proof (test or reproducible observation)
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Docs / ADRs updated if behavior or architecture changed
- [ ] Spec moved to `specs/done/` (it becomes immutable there)

## Scorecard (fill at ship — honest numbers make the process improvable)
| Metric | Value |
|---|---|
| Spec revisions | 1 (onaydan sonra: fix-3, Accessibility klavye sırası) |
| Fix rounds | 3 (fix-1, fix-2, fix-3 yalnız doküman) |
| Review findings: real / noise / deferred | 4 / 4 / 0 (Review 1–3 + VERIFY 1) |
| Regressions introduced | 1 (fix-1 keepPreviousData → Review 2 L-1, fix-2 ile kapandı) |
| Bugs escaped to production | 0 (ship anında) |
