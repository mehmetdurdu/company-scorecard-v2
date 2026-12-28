# Domain

> Kaynak: `docs/brief/sirket-karnesi-domain-brief-v2.pdf` (Alan Tanım Dokümanı v2.0) ve bootstrap
> mülakatı (2026-12-20). Burada yazmayan bir terim için anlam uydurulmaz — R-ramp ile sorulur.

## Ürün

**Şirket Karnesi (Company Scorecard):** 5–100 kişilik KOBİ'ler için çok kiracılı SaaS. Teklif → iş →
gelir planı → tahsilat → hedef zincirini tek yönetim görünümünde birleştirir.

- **Kurucu ilke:** hedef gerçekleşmesi elle girilmez; zincirden akar. Kullanıcıya çift veri girişi
  yaptıran her tasarım reddedilir.
- **Konum:** CRM değildir (iletişim geçmişi, aktivite, pazarlama yok); muhasebe programı değildir
  (fatura, KDV, resmi defter yok). Tutarlar KDV hariç yönetim rakamlarıdır.
- **Personalar:** Sahip/GM (karneyi okur, hedef koyar) · Satış (teklif hattı) · Finans/Operasyon
  (gelir planını kurar ve düzenler — Sahip de; tahsilat, gider) · Görüntüleyici (salt okunur).
  İşi açan ve kapatan yalnız Sahip'tir; Finans "Tamamlandı" / "İptal et" görmez (spec 0003, 0004).
- **v1 kapsamı:** 6 ekran (Karne, Teklif Hattı, İş ve Gelir Planı, Giderler, Hedefler, Public Teklif
  Onayı), zincirin tamamı, token'lı public onay, Excel içe aktarım (müşteri, açık teklif, gider —
  zorunlu), 4 rol + RBAC, Redis önbellekli karne, OTel/Grafana, k6 ay sonu paketi, haftalık e-posta
  özeti. **Kapsam dışı:** muhasebe entegrasyonu, çoklu para birimi, teklif PDF'i, aktivite/görev
  takibi, dış API.
- **Teslim sırası:** (1) walking skeleton — giriş, tenant, boş karne; (2) teklif; (3) iş; (4) gelir
  planı; (5) karne; (6) public onay; (7) Excel içe aktarım. Gider ve hedef ekranları ilgili karne
  dilimiyle gelir.
- **v1 başarı kriterleri:** pilot şirket 4 hafta canlı; tekliflerin ≥%80'i sistemde; aylık kapanış
  ≤30 dk; GM karneyi haftada ≥2 kez açıyor.

## Ubiquitous language

Kod tanımlayıcıları İngilizcedir (`docs/conventions.md`); aşağıdaki TR → EN eşlemesi bağlayıcıdır.

| Term | Meaning | Notes / not to be confused with |
|---|---|---|
| Kurum / Kiracı (`Organization`, tenant) | Ürünü kullanan şirket; tüm iş verisinin sahibi ve izolasyon birimi | Müşteri ile karıştırılmaz — müşteri, kurumun müşterisidir |
| Kullanıcı (`User`) | Bir kuruma bağlı kişi; tek rolü vardır: sahip · satış · finans · görüntüleyici | Bir kullanıcı tek kuruma bağlıdır (v1) |
| Müşteri (`Customer`) | Hafif kart: unvan, iletişim, etiketler; teklif ve işlerin çapası | CRM kaydı değildir — iletişim geçmişi yok |
| Teklif (`Quote`) | `TKF-YYYY-NNN` kimlikli, sürümlü satış teklifi | Revizyon ayrı teklif değildir |
| Revizyon (`QuoteRevision`) | Teklifin sürümü (R0, R1, …): tutar, kapsam notu, tarih; salt ekleme | Son sürüm = geçerli sürüm |
| Kayıp nedeni (`LossReason`) | fiyat · rakip · zamanlama · diğer | Kazanma oranı raporunu besler |
| İş (`Job`) | `İŞ-NNN` kimlikli sözleşme; kazanılan tekliften ya da doğrudan açılır | Kodda/URL'de `IS-NNN` (ASCII), ekranda `İŞ-NNN` |
| Sözleşme tutarı (`ContractAmount`) | İşin toplam tutarı; tekliften geliyorsa son revizyon tutarı | |
| Dağıtım şablonu (`AllocationTemplate`) | v1: tek seferlik · N eşit taksit (2–120) · elle (spec 0004); aylık tekrarlı (bitişli/süresiz) sonraki dilim (B-21) | Şablon çıktısından farklı kaydedilen satırlar "elle" sayılır |
| Gelir Planı Satırı (`RevenueLine`) | İşin bir döneme düşen planlanan tutarı | Fatura değildir |
| Tahsilat (`Collection`) | Satırın TAHSİL_EDİLDİ işaretlenmesi (tarih + isteğe bağlı not, ≤ 500 karakter); geri alınabilir, yerinde değiştirilmez (spec 0005) | Gerçekleşmenin tek kaynağı (nakit esası); kurallar `CollectionRules` |
| Geciken tahsilat (`Overdue`) | BEKLİYOR + dönemi geçmiş satır — **hesaplanır, durum değildir** | |
| Gider (`Expense`) | Tarih, kurum tanımlı kategori, tutar, açıklama, isteğe bağlı aylık tekrar kuralı. v1 (spec 0007): tek seferlik; tutar ₺0,01 … ₺999.999.999.999,99, en çok iki ondalık; tarih 01.01.2000 … kurumun bugünü; açıklama 1–200 karakter (kırpılır); silme kalıcıdır, eski değerler olay kaydında kalır | Karnede tarihinin ayında sayılır; kurallar `ExpenseRules`. Tekrarlı gider gelecek aylara projeksiyon üretir — ayrı spec (BR-14) |
| Gider kategorisi (`ExpenseCategory`) | Kurumun tanımladığı gider sınıfı: ad 1–40 karakter (kırpılır), kurum içinde benzersiz — büyük/küçük harf duyarsız, Türkçe kurala göre ("kira" = "Kira", "İ" = "i", "ı" ≠ "i"); kurum başına en çok 50 (spec 0007) | Kullanılan kategori silinmez, yalnız yeniden adlandırılır; yeni ad geçmiş giderlerde de görünür; kurallar `CategoryRules` |
| Hedef (`Target`) | Dönem (ay) × metrik tutarı; v1 metriği: tahsil edilen gelir. Kurum × takvim yılı başına bir kayıt (`TargetYear`): 12 ay + 4 elle çeyrek hedefi; ₺0 … ₺999.999.999.999,99, en çok iki ondalık; **boş = hedef yok, ₺0'dan farklıdır**; önceki, içinde bulunulan ve sonraki takvim yılı için girilir (spec 0006) | Çeyrek = elle hedef ya da ay toplamı; yıl = çeyrek hedeflerinin toplamı (BR-7); kurallar `TargetRules`, `TargetRollup` |
| Gerçekleşme (`Actual`) | Döneme düşen tahsilat toplamı: tahsil edilen satır, tahsilat tarihinde değil **satırın döneminde** sayılır (spec 0005, S2); İPTAL işin tahsil edilmiş satırı da sayılır (spec 0006, G2) | Elle girilmez |
| Dönem (`Period`) | Takvim ayı, `YYYY-MM` | v1'de mali yıl takvim yılıdır (spec 0006, S2); mali yıl başlangıcı kurum ayarı backlog'da (B-35) |
| Karne (`Scorecard`) | Hesaplanan görünüm: hedef vs gerçekleşme, açık hat, gelir−gider, geciken tahsilat, ileri projeksiyon | **Varlık değildir**, tablo tutulmaz |
| Teklif Hattı (`Pipeline`) | Açık teklifler (TASLAK, GÖNDERİLDİ, REVİZYONDA), durum ve yaş | Önbelleksizdir (tazelik > hız) |
| Kazanma oranı (`WinRate`) | Kazanılan / sonuçlanan (KAZANILDI + KAYBEDİLDİ) teklif oranı | VAZGEÇİLDİ paydaya girmez |
| Public teklif bağlantısı (`PublicQuoteLink`) | Müşterinin girişsiz, tekil ve süreli token ile teklifi görüp onayladığı bağlantı | İnternete açık tek yüzey |
| Olay günlüğü (`EventLog`) | Durum geçişi, revizyon, hedef değişikliği, güvenlik olayı; aktör + zaman; salt ekleme | Uygulama logu değildir |

## Business rules

- **BR-1:** Revizyonlar salt eklenir. Eski sürüm silinmez ve değiştirilmez; geçerli sürüm son sürümdür.
- **BR-2:** Teklif durum makinesi: TASLAK → GÖNDERİLDİ ⇄ REVİZYONDA → KAZANILDI | KAYBEDİLDİ |
  VAZGEÇİLDİ. Üç sonuç durumu sonludur (geri dönüş yok). KAYBEDİLDİ bir kayıp nedeni ister.
- **BR-3:** KAZANILDI → iş açılır; sözleşme tutarı son revizyonun tutarıdır. Teklifsiz (doğrudan) iş
  açılabilir. Bir teklif en fazla bir işe dönüşür.
- **BR-4:** İş durumları: AKTİF → TAMAMLANDI | İPTAL. İkisi de sonludur; iptal isteğe bağlı bir not taşır.
  İptal edilen işin kaynak teklifi KAZANILDI kalır ve yeniden işe dönüşmez. Sözleşme tutarı açılıştan sonra
  değişmez; başlangıç tarihi 01.01.2000 ile bugün + 365 gün arasındadır (spec 0003, K6, G1).
- **BR-5:** RevenueLine durumları: BEKLİYOR → TAHSİL_EDİLDİ. GECİKTİ ayrı durum değildir:
  BEKLİYOR ve dönemin son günü kurumun saat diliminde bugünden önce → GECİKTİ (hesaplanır).
- **BR-6:** Gerçekleşme yalnızca tahsilattan doğar (v1 nakit esası). Karne toplamları sorgu/görünümdür;
  ayrı toplam tablosu tutulmaz.
- **BR-7:** Çeyrek ve yıl hedefi ay hedeflerinin toplamıdır (roll-up). Elle çeyrek hedefi girilebilir;
  ay toplamından farklıysa fark uyarıyla gösterilir. Spec 0006: ay toplamı yalnız hedefi olan ayları toplar,
  hiçbir ayında hedef yoksa yoktur; elle çeyrek hedefi girilmişse çeyreğin hedefi odur, boşaltılınca ay
  toplamına döner; ay toplamı yoksa fark da yoktur; yıl hedefi çeyrek hedeflerinin toplamıdır, elle girilmez.
  v1'de mali yıl takvim yılıdır, çeyrekler takvim çeyrekleridir (S2; mali yıl ayarı B-35).
- **BR-8:** Her hedef değişikliği tarihçelenir (kim, ne zaman, eski değer). EventLog salt eklenir.
  Spec 0006: değişen her dönem için bir `target.changed` olayı {dönem, eski, yeni, geçmiş dönem düzeltmesi};
  tarihçe bu olaylardan okunur, ayrı tablo yoktur. Biten ayın (içinde bulunulan aydan önceki) ya da biten
  çeyreğin hedefini değiştirmek ya da kaldırmak geçmiş dönem düzeltmesidir; biten döneme ilk giriş değildir
  (BR-12 emsali). İlk girişten sonra en az bir kez değişen dönem "değişti" işareti taşır.
- **BR-9:** Dağıtım: satırların toplamı her zaman sözleşme tutarına eşittir. N eşit taksitte her taksit
  kuruşa aşağı kesilir (`floor(tutar × 100 / N) / 100`), kalan kuruş farkı son taksite eklenir; sözleşme
  tutarı N kuruştan azsa N reddedilir (`docs/conventions.md`, Data rules; spec 0004, G1).
- **BR-10:** Kısmi tahsilat satırı böler: tahsil edilen kısım TAHSİL_EDİLDİ, kalan aynı dönemde yeni bir
  BEKLİYOR satırı olur. Bölme toplamı korur. Ayrıca "kısmi" durumu yoktur. Tahsil edilen tutar ₺0,01 ile
  satır tutarı arasındadır (eşit = tam tahsilat; fazlası reddedilir), tarih 01.01.2000 ile kurumun bugünü
  arasındadır. Tahsil edilen kısım üstte, kalan hemen altında durur; plan 120 satırdayken kısmi tahsilat
  reddedilir, tam tahsilat yapılır. Geri alma satırı BEKLİYOR'a döndürür, bölünmüş satırları birleştirmez.
  Tahsil edilmiş satır planda kilitlidir: şablonlar yalnız kalanı (sözleşme − tahsil edilen) dağıtır; İPTAL
  işte tahsilat işlenmez ve geri alınmaz (spec 0005).
- **BR-11:** Süresiz aylık işlerde satırlar ileriye 12 ay üretilir ve süre ilerledikçe uzatılır; bitişli
  işlerde ufuk sözleşme sonudur.
- **BR-12:** Ay kapanışı kilitlenmez (v1). Geçmiş döneme dokunan her değişiklik EventLog'a "geçmiş
  dönem düzeltmesi" olarak yazılır. Gelir planında: kurulu planın, içinde bulunulan aydan önceki
  dönemlerdeki (dönem, tutar) satırları değişirse düzeltmedir; ilk kurulum, geçmiş dönemli olsa da, değildir
  (spec 0004, G3). Tahsilatta: geçmiş dönemli (geciken) satırı tahsil etmek normal akıştır; geçmiş dönemli
  satırda tahsilatı geri almak kapanmış ayın gerçekleşmesini düşürür ve düzeltmedir (spec 0005, G3).
  Giderde: biten aya (içinde bulunulan aydan önceki) dokunan değişiklik ya da silme düzeltmedir ve etkilenen
  her biten ayla işaretlenir; tarihi değişen gider eski ve yeni tarihin ayını etkiler; biten aya ilk giriş
  düzeltme değildir. Kategori ekleme, yeniden adlandırma ve silme tutar değiştirmediği için düzeltme değildir
  (spec 0007, G2, G4).
- **BR-13:** Tutarlar KDV hariçtir, tek para birimi (kurum ayarı) ile tutulur.
- **BR-14:** Tekrarlı gider gelecek aylara projeksiyon üretir; ay içinde öneri olarak gelir, tek tıkla
  onaylanınca gider kaydı olur. Spec 0007 yalnız tek seferlik gideri kurar; tekrar kuralı ve projeksiyon
  ayrı spec'tir.
- **BR-16:** Teklif numarası `TKF-YYYY-NNN`: kurum × takvim yılı sayacı; yıl kurumun saat dilimine göredir
  (31 Aralık 23:30 İstanbul → o yıl). En az üç hane, 1000'den sonra dört hane; numara boşluksuz verilmek
  zorunda değildir ama asla tekrarlanmaz (spec 0002, S5).
- **BR-17:** Teklifin geçerlilik tarihi zorunludur, varsayılanı bugün + 30 gün, geçmiş bir tarih olamaz.
  Süresi geçen açık teklif "süresi geçti" etiketi taşır; durumu kendiliğinden değişmez (spec 0002, G1).
- **BR-18:** İş numarası `İŞ-NNN`: kurum sayacı, yılla sıfırlanmaz; en az üç hane, 1000'den sonra dört hane;
  boşluksuz verilmek zorunda değildir ama asla tekrarlanmaz. Adreslerde ASCII `IS-NNN` (spec 0003, K3).
- **BR-15:** Public onay, müşteriye gösterilen revizyona bağlanır; arada yeni revizyon oluştuysa onay
  reddedilir ve güncel özet yeniden gösterilir. Onay kaydı değiştirilemez ve işin açılışını tetikler.

## Key domain invariants

- Bir kiracının verisi hiçbir yoldan başka kiracıya görünmez (sorgu, önbellek, log, hata mesajı).
- Gerçekleşme hiçbir ekrandan elle girilemez.
- Bir işin gelir planı satırlarının toplamı = sözleşme tutarı (bölme ve elle düzenleme dahil).
- Revizyon, onay kaydı ve EventLog satırları değiştirilmez ve silinmez.
- Karne rakamları saklanmaz; her zaman zincirden hesaplanır (önbellek yalnız hesaplanmış değerin kopyasıdır).

## Sensitive areas

- **Tenant izolasyonu ve RBAC** — `tenant_id` global filtresi, pipeline yetki adımı, başka kiracının
  kaydına 404, önbellek anahtarları. Hata = başka şirketin finans verisi sızar.
- **Kimlik** — parola hash'i, JWT/yenileme, Google/Microsoft girişi, brute force kilidi.
- **Public teklif bağlantısı** — token üretimi ve saklanması, süre, rate limit, değiştirilemez onay kaydı.
- **Para** — tutarlar, dağıtım ve yuvarlama, tahsilat ve bölme, hedef ve karne hesapları.

## Açık kararlar (bootstrap'ta ertelendi)

v1'de karar: nakit esası, KDV hariç gösterim, tek hedef metriği (tahsil edilen gelir). Tahakkuk esası,
brüt gösterim ve ek hedef metrikleri `specs/backlog.md`'dedir. Fiyatlama, public onayın hukuki değeri ve
KVKK yükümlülükleri ürün/hukuk kararıdır (bkz. `specs/backlog.md`).
