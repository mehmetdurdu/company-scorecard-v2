# Spec 0006 — Hedefler ve karne: hedef → gerçekleşen, geciken tahsilat

- Status: In progress
- Mode: lite
- Plan: `specs/plans/0006-plan.md`
- Self-critique: done

## Intent

Gelir planı ve tahsilat sistemde (spec 0004, 0005), ama şirket sahibi "hedefin neresindeyiz?" sorusunu hâlâ Excel'den
cevaplıyor: hedefler sistemde yok, karnenin kartları boş. Bu dilimle Sahip, Hedefler ekranında ay bazında gelir hedefi
girer (v1 metriği: tahsil edilen gelir); karnenin "Hedef → Gerçekleşen" kartı içinde bulunulan çeyreğin hedefini,
tahsilattan kendiliğinden oluşan gerçekleşmeyle karşılaştırır, "Geciken tahsilat" kartı vadesi geçmiş ama tahsil
edilmemiş tutarı gösterir. Hedef değişiklikleri tarihçeli tutulur; hedefi küçültüp tutturmak görünür olur. Başarı: GM
karneyi açtığında çeyreğin hedefini, gerçekleşmesini ve geciken tahsilatı elle hiçbir şey girmeden görür; gerçekleşme
yalnız tahsilattan doğar (BR-6). Bilinçli olarak yapılmayanlar: giderler ve "gelir − gider" kartı, aylık hedef /
gerçekleşme grafiği, ileri projeksiyon, geciken tahsilatlar listesi, karne önbelleği, mali yıl ayarı, ek hedef
metrikleri (B-3).

Netleştirme kararları (2026-12-27, MehmetDurdu25): S1 RBAC matrisine uyulur: Hedefler ekranını yalnız Sahip görür ve
yazar; Satış, Finans ve Görüntüleyici çeyreğin hedefini ve gerçekleşmesini yalnız karne kartında görür; S2 v1'de mali
yıl takvim yılıdır, çeyrekler takvim çeyrekleridir; mali yıl başlangıcı ayarı backlog'dadır; S3 elle çeyrek hedefi
dahildir: girilmişse çeyreğin hedefi odur, ay toplamından farkı Hedefler ekranında ve kartta uyarıyla görünür; yıl
hedefi çeyreklerin toplamıdır, elle girilmez; S4 hedef önceki, içinde bulunulan ve sonraki takvim yılı için girilir;
tutar ₺0 ile ₺999.999.999.999,99 arasında, en çok iki ondalık; boş "hedef yok"tur, ₺0'dan farklıdır; aylar tek formda
toplu kaydedilir, hatalar alan bazında tek gönderimde; S5 geçmiş ayın hedefi değiştirilebilir (kilit yok, B-2); biten
ayın ya da çeyreğin değişikliği "geçmiş dönem düzeltmesi" olarak işaretlenir; değişmiş ay "değişti" işareti taşır ve
tarihçesi (kim, ne zaman, eski → yeni) açılır; S6 her ay satırında geçen yılın aynı ayının gerçekleşmesi salt okunur
görünür; S7 kartlar: hedef, gerçekleşen, yüzde ve ilerleme çubuğu; hedef yoksa "Hedef girilmemiş", Sahip'e "Hedef gir"
bağlantısı; geciken kartı toplam tutar ile satır ve iş sayısı; tasarım mevcut mockup'a eklenen artboard 11–12; karne
önbelleği bu dilime girmez.

Öz eleştiri kararları (2026-12-27, MehmetDurdu25): G1 "değişti" işareti yalnız ilk girişten sonra en az bir kez
değişmiş dönemde görünür, tarihçe ilk girişi de gösterir; G2 İPTAL işin tahsil edilmiş satırları gerçekleşmeye sayılır
(nakit geldi, nakit esası); G3 yüzde tam sayıya aşağı yuvarlanır (%68,9 → %68), çubuk %100'de dolu kalır; G4 İPTAL işin
BEKLİYOR satırları geciken tahsilata sayılmaz; G5 bu dilimde olmayan karne bölümleri "… sonraki sürümde" der; G6 seed
her kurumda içinde bulunulan yılın 12 ayına hedef kurar (Boreas ₺80.000, Ege ₺60.000), Boreas'ta içinde bulunulan
çeyreğe ay toplamı + ₺10.000 elle hedef girer, her kurumda biten bir ayın hedefini bir kez değiştirir; G7 tek spec kalır.

## Requirements

1. **Hedefler ekranı.** Sahip menüde "Hedefler"i görür. Ekran bir takvim yılının 12 ayını gösterir; yıl seçimi önceki,
   içinde bulunulan ve sonraki takvim yılıdır (kurumun saat diliminde), varsayılan içinde bulunulan yıldır. Her ay
   satırında: ay, hedef alanı (₺) ve geçen yılın aynı ayının gerçekleşmesi (salt okunur, Requirement 6). Her çeyreğin
   altında çeyrek satırı, en altta yıl satırı bulunur (Requirement 4).
2. **Kaydetme.** Sahip ay hedeflerini ve elle çeyrek hedeflerini düzenler, "Hedefleri kaydet" ile yılın hedeflerini bir
   kerede kaydeder. "Vazgeç" kaydedilmemiş değişiklikleri bırakır, hiçbir şey değişmez. Değeri değişmeyen ay ya da
   çeyrek için kayıt ve olay oluşmaz. Hedef alanını boşaltmak hedefi kaldırır.
3. **Hedef kuralları.** Hedef ₺0 ile ₺999.999.999.999,99 arasındadır (sınırlar dahil), en çok iki ondalık hanedir;
   girişte bin ayracı kabul edilir. Boş alan "hedef yok" demektir ve ₺0'dan farklıdır: ₺0 bir hedeftir. Negatif, sayı
   olmayan, ikiden fazla ondalıklı ya da üst sınırı aşan tutar reddedilir. Hedef yalnız önceki, içinde bulunulan ve
   sonraki takvim yılının ayları ve çeyrekleri için girilir; başka yıl reddedilir.
4. **Çeyrek ve yıl (BR-7).** Çeyreğin ay toplamı, o çeyrekte hedefi olan ayların toplamıdır; hiçbir ayında hedef yoksa
   ay toplamı yoktur ("—"). Sahip bir çeyreğe elle çeyrek hedefi girebilir; girilmişse çeyreğin hedefi odur, girilmemişse
   ay toplamıdır. Elle çeyrek hedefi ay toplamından farklıysa çeyrek satırında "Aylar toplamı ₺X · fark ₺Y" uyarısı
   görünür. Elle çeyrek hedefini boşaltmak çeyreği ay toplamına döndürür. Yıl hedefi çeyrek hedeflerinin toplamıdır ve
   elle girilmez; hiçbir çeyreğin hedefi yoksa yıl hedefi yoktur.
5. **Tarihçe (BR-8).** Her hedef değişikliği (ay ya da elle çeyrek hedefinin eklenmesi, değiştirilmesi, kaldırılması)
   kimin yaptığı, ne zaman yapıldığı, eski ve yeni değerle kalıcı olarak kaydedilir; kayıtlar değiştirilmez ve
   silinmez. Biten bir ayın (kurumun saat diliminde içinde bulunulan aydan önceki ay) ya da biten bir çeyreğin hedefini
   değiştirmek "geçmiş dönem düzeltmesi" olarak, etkilenen dönemle ayrıca işaretlenir. İlk girişten sonra en az bir kez
   değişmiş ay ya da çeyrek Hedefler ekranında "değişti" işareti taşır; işaret tarihçeyi açar: en yeni üstte, her
   kayıtta eski → yeni değer ("—" hedef yok demektir), kim, ne zaman ve varsa "geçmiş dönem düzeltmesi" etiketi. İlk
   giriş tarihçede görünür. Hiç değişmemiş (yalnız ilk girişi olan) dönemde işaret yoktur (G1).
6. **Gerçekleşme (BR-6).** Bir ayın gerçekleşmesi, dönemi o ay olan TAHSİL_EDİLDİ gelir planı satırlarının toplamıdır
   (satırın döneminde sayılır, tahsilat tarihinde değil — spec 0005, S2); çeyreğin gerçekleşmesi aylarının toplamıdır.
   İPTAL edilmiş işin daha önce tahsil edilmiş satırları da sayılır: para gelmiştir (G2). Gerçekleşme hiçbir ekrandan
   elle girilmez.
7. **Karne: Hedef → Gerçekleşen kartı.** Kart içinde bulunulan takvim çeyreğini gösterir (başlık "Q4 HEDEFİ →
   GERÇEKLEŞEN"): gerçekleşen tutar, çeyreğin hedefi, gerçekleşme yüzdesi ve ilerleme çubuğu. Yüzde %100'ü geçebilir;
   çubuk %100'de dolu kalır. Çeyreğin hedefi elle girilmişse ve ay toplamından farklıysa kartta "elle hedef · aylar
   toplamı ₺X" notu görünür. Çeyreğin hedefi yoksa kartta gerçekleşen tutar ve "Hedef girilmemiş" görünür; Sahip ayrıca
   Hedefler ekranına giden "Hedef gir" bağlantısını görür, diğer roller görmez. Hedef ₺0 ise yüzde ve çubuk
   gösterilmez, "hedef ₺0" yazar. Yüzde tam sayıya aşağı yuvarlanır (₺172.250 / ₺250.000 = %68,9 → "%68"); hedef
   tutturulmadan "%100" görünmez (G3).
8. **Karne: Geciken tahsilat kartı.** Kart GECİKTİ etiketli (BEKLİYOR ve dönemi geçmiş — BR-5) satırların toplamını,
   satır sayısını ve iş sayısını gösterir ("3 satır · 2 iş"). Geciken satır yoksa "₺0" ve "Geciken tahsilat yok"
   görünür. İPTAL edilmiş işin BEKLİYOR satırları sayılmaz (G4).
9. **Karnenin diğer bölümleri.** "Açık teklif hattı" kartı 0002'deki gibidir. Bu dilimde olmayan bölümler ("Bu ay gelir
   − gider" kartı, aylık hedef vs gerçekleşme grafiği, geciken tahsilatlar listesi, gider dağılımı) yanıltıcı olmayan bir
   boş durum gösterir (G5): gelir − gider kartı ve gider dağılımı "Giderler sonraki sürümde", grafik "Grafik sonraki
   sürümde", geciken tahsilatlar listesi "Liste sonraki sürümde · toplam yukarıdaki kartta".
10. **Güncellik.** Karne ve Hedefler ekranı her açılışta güncel veriyi gösterir: bir tahsilat, geri alma ya da hedef
    değişikliği karnenin bir sonraki açılışında görünür. Tutar gösterimi 0004 Requirement 7'deki gibidir.
11. **Eşzamanlılık.** Sahip Hedefler ekranındayken aynı yılın hedefleri başka biri tarafından kaydedildiyse kayıt
    reddedilir ("Hedefler siz bakarken değişti"), hiçbir hedef değişmez ve kullanıcı güncel hali görür.
12. **Roller (RBAC).** Sahip: Hedefler ekranını görür, hedef yazar; karnede iki kartı ve "Hedef gir" bağlantısını görür.
    Satış, Finans ve Görüntüleyici: menüde "Hedefler" yoktur; ekranın adresine gidenler "Bu sayfaya erişiminiz yok"
    görür; hedefleri okuma ve yazma istekleri "yetkiniz yok" ile reddedilir, hiçbir şey değişmez; karnede iki kartı
    okurlar.
13. **Kiracı izolasyonu.** Hedefler, gerçekleşme ve kartlar yalnız kullanıcının kendi kurumunun verisinden oluşur;
    başka kurumun hedefleri istendiğinde "bulunamadı" döner, varlığı anlaşılmaz.
14. **Doğrulama.** Geçersiz hedefler alan bazında, tek gönderimde, alanın altında mesajla reddedilir; hiçbir hedef
    değişmez.
15. **Demo verisi (G6).** Demo seed her kurumda, seed gününün takvim yılının 12 ayına hedef kurar: Boreas ayda
    ₺80.000, Ege ayda ₺60.000. Boreas'ta seed gününün çeyreğine, o çeyreğin ay toplamından ₺10.000 fazla elle çeyrek
    hedefi girer (fark uyarısı görünür). Her kurumda seed gününden önce biten bir ayın hedefini bir kez değiştirir
    (Boreas ₺80.000 → ₺70.000, Ege ₺60.000 → ₺55.000), bu değişiklik "geçmiş dönem düzeltmesi" olarak kaydedilir;
    seed günü yılın ilk ayındaysa değişiklik bir önceki yılın Aralık ayına yapılır. Daha önce (0005 ile) seed edilmiş
    bir veritabanına da eklenir; hedefi zaten olan kuruma dokunulmaz. Tekrar çalıştırmak hedefleri ve tarihçeyi
    çoğaltmaz.

## User experience

- **Flow:**
  - Sahip: menü → Hedefler → yıl (varsayılan içinde bulunulan) → ay hedeflerini ve isteğe bağlı elle çeyrek hedefini
    girer → "Hedefleri kaydet" → çeyrek ve yıl toplamları, fark uyarısı ve değişmiş ayların işareti güncellenir.
  - Sahip: "değişti" işareti → tarihçe → "Kapat".
  - Herkes: Karne → "Q4 hedefi → gerçekleşen" ve "Geciken tahsilat" kartları. Hedef yoksa Sahip "Hedef gir" ile
    Hedefler ekranına gider.
- **States:**
  - S-1 Hedefler ekranı: yıl seçimi, 12 ay, hedef alanları, geçen yıl gerçekleşen, çeyrek satırları (ay toplamı ya da
    elle hedef + fark uyarısı), yıl satırı, "değişti" işareti — artboard "11 · Hedefler (0006)"
  - S-2 Kaydederken düğmeler ve alanlar pasif — artboard "11"
  - S-3 Alan hataları: negatif, ikiden fazla ondalık, sayı olmayan, üst sınırı aşan — artboard "11"
  - S-4 Tarihçe: eski → yeni, kim, ne zaman, "geçmiş dönem düzeltmesi" etiketi — artboard "11"
  - S-5 Çakışma: "Hedefler siz bakarken değişti" + "Güncel hali göster" — artboard "11"
  - S-6 Erişim yok (Satış, Finans, Görüntüleyici): "Bu sayfaya erişiminiz yok" + "Karneye dön" — artboard "11"
  - S-7 Dolu karne: "Q4 hedefi → gerçekleşen" (yüzde, çubuk, elle hedef notu) ve "Geciken tahsilat" kartları; açık hat
    kartı; bu dilimde olmayan bölümler — artboard "12 · Karne: hedef ve geciken tahsilat (0006)"
  - S-8 Hedef girilmemiş kartı: Sahip ("Hedef gir" bağlantılı) ve diğer roller (bağlantısız) — artboard "12"
  - S-9 Hedef aşıldı: çubuk dolu, yüzde %100'ün üstünde — artboard "12"
  - S-10 Geciken tahsilat yok — artboard "12"
  - Hedefler ekranının yükleniyor ve yüklenemedi durumları, karnenin yükleniyor ve yüklenemedi durumları 0001 ve
    0003'teki gibidir.
- **Design reference:** Claude artifact mockup — https://claude.ai/artifact/AfmjA9UW1yHJPABNdvkbG7 , sabit sürüm
  `1798357967-b82a` (2026-12-27, "spec 0006 mockup v1"), artboard 11–12; karnenin genel düzeni 0001 mockup'ındadır
  (https://claude.ai/artifact/MqbzJvMxh2V4XqZZCf2o5c , `1797758428-2130`). Mockup'ın sonraki sürümleri bu spec'i
  değiştirmez; tasarım değişikliği spec değişikliğidir (R-08). Kaynak: brief Akış C, Akış D ve Ekran 1
  (`docs/brief/sirket-karnesi-domain-brief-v2.pdf`, s. 3).
- **Accessibility:** Hedefler formu klavyeyle kullanılabilir (yıl → aylar sırayla → elle çeyrek hedefi → kaydet); her
  alanın erişilebilir adı ayı ve yılı söyler ("Kasım 2026 hedefi"); hatalar alanla ilişkilendirilir; "değişti" işaretinin
  adı dönemi söyler ("Kasım 2026 hedefi değişti, tarihçeyi göster"); tarihçe klavyeyle kapanır ve odak işarete döner;
  ilerleme çubuğu yüzdeyi metinle de taşır; uyarılar yalnız renkle verilmez; metin kontrastı en az 4.5:1; dokunma
  hedefleri en az 44 px.
- **Cihaz:** Hedefler ekranı masaüstü önceliklidir, 360 px'te yatay kaydırma olmadan kullanılır. Karne 360 px'ten
  itibaren yatay kaydırma olmadan okunur (0001 Requirement 9); kartlar alt alta dizilir.

## Constraints & out of scope

- Sensitive area: Para
- Sensitive area: Tenant izolasyonu ve RBAC
- Performans: karne soğuk açılışta < 2 sn (brief §8, kurum başına ≤10 kullanıcı, ≤2.000 teklif/yıl); önbellek yok.
- Split: proposed 0006 Hedefler ekranı + 0007 karne kartları (13 AC, iki yetenek, SIZE eşiğinin üstü); kept as one —
  MehmetDurdu25, 2026-12-27, hedef olmadan kart anlamsız, kart olmadan hedefin görünür faydası yok; hassas alan zinciri
  bir kez koşsun (0003–0005 emsali) (G7).
- Domain etkisi: `docs/domain.md` Hedef ve Gerçekleşme terimleri, BR-7 ve BR-8 bu kararlarla netleşir (takvim yılı,
  boş ≠ ₺0, elle çeyrek önceliği, geçmiş dönem düzeltmesi); `docs/security.md` RBAC matrisi değişmez; 0001'in "mali
  yıl başlangıcına göre çeyrek hedefler dilimiyle gelir" notu S2 ile kapanır (mali yıl ayarı backlog'a).
- **Out of scope:** giderler ve "bu ay gelir − gider" kartı; aylık hedef vs gerçekleşme grafiği; ileri 3 ay
  projeksiyonu; geciken tahsilatlar listesi ve hatırlatma; karne önbelleği; mali yıl başlangıcı ayarı; elle yıl hedefi;
  ek hedef metrikleri (B-3); ay kapanışı kilidi (B-2); hedeflerin Excel'den içe aktarımı; olay kaydının hedef tarihçesi
  dışında ekranda gösterimi; e-posta özeti.

## Acceptance criteria

- [ ] AC-1 — Sahip Hedefler ekranında içinde bulunulan yılın 12 ayına hedef girer ve kaydeder; yeniden açıldığında
  değerler, çeyrek satırları (ay toplamı) ve yıl satırı doğru görünür; önceki ve sonraki yıl seçilebilir, başka yıl
  reddedilir; "Vazgeç" hiçbir şeyi değiştirmez; değişmeyen dönem için olay yazılmaz.
- [ ] AC-2 — Hedef sınırları: ₺0 ve ₺999.999.999.999,99 kabul edilir; negatif, üst sınırı aşan, ikiden fazla ondalıklı ve
  sayı olmayan tutar alan bazında tek gönderimde reddedilir, hiçbir hedef değişmez; boş alan "hedef yok" olarak saklanır
  ve ₺0'dan ayrılır; bin ayracı kabul edilir.
- [ ] AC-3 — Çeyrek ve yıl (BR-7): ay toplamı yalnız hedefli ayları toplar, hedefsiz çeyrekte "—"; elle çeyrek hedefi
  girilince çeyreğin hedefi o olur ve ay toplamından farkı uyarıyla görünür; boşaltılınca ay toplamına döner; yıl hedefi
  çeyrek hedeflerinin toplamıdır.
- [ ] AC-4 — Tarihçe (BR-8): her ekleme, değiştirme ve kaldırma kim, ne zaman, eski ve yeni değerle kaydedilir; kayıtlar
  değiştirilemez ve silinemez; biten ayın ya da çeyreğin değişikliği etkilenen dönemle "geçmiş dönem düzeltmesi" olarak
  işaretlenir, içinde bulunulan ay ya da gelecek dönemin değişikliği işaretlenmez; Hedefler ekranında tarihçe en yeni
  üstte görünür.
- [ ] AC-5 — Geçen yıl gerçekleşen: her ay satırında geçen yılın aynı ayının gerçekleşmesi (dönemi o ay olan tahsil
  edilmiş satırların toplamı) görünür; tahsilat ya da geri alma sonrası yeniden açılışta güncellenir.
- [ ] AC-6 — Hedef → Gerçekleşen kartı: içinde bulunulan çeyreğin hedefini (elle ya da ay toplamı), gerçekleşmesini
  (satırın döneminde sayılır; çeyrek dışındaki dönemin tahsilatı sayılmaz), yüzdeyi ve çubuğu doğru gösterir; %100 üstü,
  elle hedef notu, hedef ₺0 ve hedef yok durumları Requirement 7'deki gibidir.
- [ ] AC-7 — Geciken tahsilat kartı: GECİKTİ etiketli satırların toplamını, satır ve iş sayısını kuruş kaybı olmadan
  gösterir; TAHSİL_EDİLDİ ve dönemi geçmemiş satırlar sayılmaz; geciken yoksa "Geciken tahsilat yok".
- [ ] AC-8 — Bu dilimde olmayan karne bölümleri Requirement 9'daki boş durumu gösterir; açık teklif hattı kartı 0002'deki
  gibi kalır.
- [ ] AC-9 — Eşzamanlılık: başka biri aynı yılın hedeflerini kaydettikten sonra eski hale dayanan kayıt "Hedefler siz
  bakarken değişti" ile reddedilir, hiçbir hedef değişmez, kullanıcı güncel hali görür; aynı anda gelen iki kayıttan
  yalnız biri işlenir.
- [ ] AC-10 — RBAC: Sahip Hedefler ekranını görür ve yazar; Satış, Finans ve Görüntüleyici menüde "Hedefler"i görmez,
  adreste "Bu sayfaya erişiminiz yok" görür, okuma ve yazma istekleri reddedilir ve hiçbir şey değişmez; dört rol de
  karnede iki kartı okur; "Hedef gir" bağlantısını yalnız Sahip görür.
- [ ] AC-11 — İzolasyon: başka kurumun hedeflerine okuma ve yazma "bulunamadı" döner; kartlar ve gerçekleşme başka kurumun
  hedefini, tahsilatını ya da geciken satırını içermez.
- [ ] AC-12 — Ekran durumları S-1…S-10 kullanıcı deneyimindeki gibi görünür (S-2 kaydederken pasif); Hedefler ekranı ve
  karne 360 px'te yatay kaydırma olmadan kullanılır; dokunma hedefleri en az 44 px; klavye yolu ve odak dönüşü
  Accessibility'deki gibidir.
- [ ] AC-13 — Demo seed Requirement 15'teki hedefleri kurar; ikinci çalıştırma hedef ve tarihçe sayılarını değiştirmez;
  daha önce seed edilmiş veritabanına da eklenir.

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
