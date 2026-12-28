# ADR 0004 — Ajan modeli, effort ve token maliyeti politikası (revizyon: segment başına oturum, BUILD'de arayüz içerik kontrolü)

- Status: Accepted
- Date: 2026-12-27

## Context

ADR 0003 (2026-12-27) maliyeti üç katmanla düşürmeyi seçti: SHIP'ten sonra yeni oturum, israfı kaynağında önleme
(BUILD'de 360/1280/1440 px ölçümü, küçük düzeltme diff'leri için yeni ve dar reviewer, kısa alt ajan raporları) ve
model × effort tablosu. 0003 tasarrufun ölçülmüş değil, beklenti olduğunu kabul ediyordu. Spec 0006 (Hedefler ve
karne) bu politikayla yürüyen ilk özellik oldu; oturum dökümlerindeki `usage` alanlarından ölçüldü. Dolar tutarları
API liste fiyatıyla tahmindir (Opus 5.5: $4 girdi, $8 bir saatlik önbellek yazma, $0,20 önbellek okuma, $20 çıktı;
Sonnet 5.5 yarısı — platform.claude.com/docs/en/about-claude/pricing, 2026-12-27).

| | 0005 Tahsilat | 0006 Hedefler |
|---|---|---|
| Toplam token | 96,6 M | 96,2 M |
| Tahmini maliyet | ≈ $44 | ≈ $49 |
| Düzeltme turu | 3 | 3 |

0003'ün işe yarayan kısımları:

- Düzeltme diff'leri için her seferinde yeni reviewer: 0006'da tur başına $0,63–1,13. 0005'te devam ettirilen tek
  reviewer'ın 4 turu $5,95 idi; 0006'nın 4 review turu toplam $5,07.
- Ekran çekimi ve ölçüm Sonnet/medium'da: tur başına ≈ $0,35, bir Opus QA turunun altıda biri. Bir şey kaçırmadı.
- Kalite: bütün yargı işleri Opus/high'da kaldı; 41 kasıtlı bozma yapıldı; hassas alan kapıları insandaydı.

Maliyeti düşürmeyen iki kalem:

1. **Özellik içinde biriken bağlam.** BUILD'den SHIP'e kadar (BUILD, 4 review turu, 3 fix turu, 3 VERIFY turu) tek
   oturum sürdü: 49 M önbellek okuma, ≈ $20,41 — toplamın %42'si. 0003 yalnız "SHIP'ten sonra yeni oturum" diyordu.
2. **Arayüz kaynaklı düzeltme turları.** Fix-2 (VERIFY r1 M-1: çeyrek hedefi "geçen yıl gerçekleşen" sütununda; L-1:
   alt başlık kuralla çelişiyor) ve fix-3 (VERIFY r2 L-1: boş elle çeyrek alanında "hedef yok" yer tutucusu)
   arayüzden çıktı. Bu iki turun inceleme, QA ve çekim maliyeti ≈ $7,6. BUILD'deki ölçüm taşma, yığılma ve 44 px
   hedefleri yakaladı; bir tutarın yanlış sütunda durmasını ya da ekran metninin bir iş kuralıyla çelişmesini
   yakalamadı. Bu, 0003'ün "iki ya da daha fazla düzeltme turu arayüz kaynaklı çıkarsa BUILD ölçüm adımı genişletilir"
   tetikleyicisidir.

Ek gözlem: hassas alanda yalnız metin değiştiren fix-3 diff'i Opus/high ile yeniden incelendi; 0003'e göre
Sonnet/medium yeterdi. Fark ≈ $0,3. İnsan bunun Opus/high'da kalmasını tercih etti (aşağıda, karar 4).

## Decision

ADR 0003'ün yerini alırız: politikanın tamamı bu belgededir. 0003'ten farkları üç maddedir — oturum SHIP'te değil
**her segmentte** yenilenir; arayüz değiştiren BUILD teslimden önce **Sonnet/medium içerik kontrolünden** geçer;
**hassas alanda bütün yeniden incelemeler Opus/high'dır** (0003'ün "küçük diff → Sonnet" kuralı hassas alanda
uygulanmaz).

**1. Oturum disiplini — segment başına oturum.**
- Bir özellik dört oturum grubunda yürür: (a) ANALYZE ve PLAN — her biri yeni oturumda, (b) BUILD, (c) REVIEW → triyaj →
  düzeltme turu → yeniden REVIEW döngüsü, (d) VERIFY → triyaj → düzeltme turu döngüsü. Her VERIFY turu yeni oturumda
  başlar. SHIP, son temiz VERIFY'ı kaydeden oturumda yapılabilir.
- Segmenti bitiren ajan devir notunu dosyaya yazar (plan `## Build evidence`, `## Triage`, gerekirse hafıza) ve notun
  son satırında açıkça "/clear ile yeni oturum, sonra `scripts/status`" der. Ajan oturumu kendisi kapatamaz; kapatmak
  insandadır.
- Yeni oturum "nerde kalmıştık" ile `scripts/status` ve dosyalardan devam eder; sohbette kalmış ama dosyaya yazılmamış
  hiçbir karar kalmaz.
- Kapı onayının mekanik devamı (madde 4) aynı oturumda sürer; segment sınırı yalnız devir notunda çizilir.
- Effort her segmentin başında seçilir ve segment boyunca oynatılmaz.

**2. İsrafı önleme.**
- Arayüz değiştiren her BUILD adımı teslimden önce gerçek CSS ile 360, 1280 ve 1440 px'te ölçülür (taşma, yığılma
  eşiği, 44 px hedefler).
- **Yeni: arayüz içerik kontrolü.** Arayüz değiştiren BUILD, teslimden önce bir Sonnet/medium alt ajana içerik
  kontrolü yaptırır. Girdi: üç genişlikteki ekran görüntüleri, spec'in User experience bölümü, sabitlenmiş mockup
  sürümü ve ilgili BR-n kuralları. Soru: her tutar doğru sütun başlığının altında mı; ekrandaki her metin (başlık, alt
  başlık, yer tutucu, not, boş durum) spec ve iş kurallarıyla tutarlı mı; mockup'tan sapma var mı. Bu bir REVIEW
  değildir ve VERIFY'ın yerini tutmaz: bulgular BUILD içinde düzeltilir, plan `## Build evidence`'a tek satırla yazılır.
- Hassas alan dışında, küçük ve iş mantığına dokunmayan (stil, metin, test düzeni) bir düzeltme diff'i, önceki
  reviewer devam ettirilerek değil, yalnız diff, bulgu ve ilgili spec maddesiyle başlatılan yeni bir Sonnet/medium
  reviewer'la incelenir. Hassas alanda yeni reviewer yine her turda yeni başlatılır, ama Opus/high'dır.
- Plan, bağımsız plan check'e gitmeden önce `prompts/review.md` §Plan check listesine göre yazan tarafından gözden
  geçirilir; bağımsız check yine yapılır.
- Alt ajanlardan rapor olarak kriter ↔ kanıt tablosu, bulgular (kelimesi kelimesine) ve başlatılan/durdurulan süreçler
  istenir; kanıt anlatısı kısa tutulur.

**3. Model × effort tablosu.**

| İş | Model | Effort |
|---|---|---|
| ANALYZE (netleştirme, spec, öz eleştiri) | Opus | high |
| PLAN ve bağımsız plan check | Opus | high |
| BUILD — hassas adımlar (para kuralı, eşzamanlılık, tenant, yetki) | Opus | high |
| BUILD — web, seed, dokümantasyon | Opus | medium |
| BUILD — arayüz içerik kontrolü (yeni) | Sonnet | medium |
| REVIEW — hassas alan: ilk inceleme ve **her** düzeltme turunun yeniden incelemesi | Opus | high |
| REVIEW — hassas alan dışı: küçük düzeltme diff'lerinin yeniden incelemesi | Sonnet | medium |
| VERIFY — kriter tablosu, kasıtlı bozmalar, kanıt değerlendirmesi | Opus | high |
| VERIFY — uygulamayı başlatma, ölçüm, ekran görüntüsü | Sonnet | medium |
| Mockup artboard'ları | Sonnet | medium |
| Kod ve dosya araması | Haiku ya da Sonnet | low–medium |

Hiçbir aşamada `max` ve `xhigh` kullanılmaz; kalite taşıyan işlerde (inceleme, VERIFY değerlendirmesi, hassas BUILD)
`low` kullanılmaz. Hassas alan dışındaki küçük özelliklerde REVIEW ve VERIFY Sonnet/medium ile yapılabilir. Fable,
Opus'un aynı sorunda tekrar tekrar takıldığı tek bir iş için, insan isterse kullanılır. Ana oturumun modelini ve
effort'unu insan seçer; alt ajanlara model ve effort her çağrıda bu tabloya göre verilir.

**4. Kapı sonrası mekanik adımlar.** (0003'ten değişmeden.) İnsan bir kapıyı onaylayınca o kapının doğal devamı ayrıca
sorulmaz: "triyaj onaylandı" → onaylanan düzeltmeler, denetimler ve kuralın istediği yeniden inceleme; "VERIFY temiz"
→ dalın push'u ve PR'ın açılması (taslak değil, SHIP kapısını bekleyen). Bu, push ve PR için kalıcı bir izindir.
Kapıların kendisi — spec onayı, hassas alanda plan onayı ve triyaj, SHIP — ve birleştirme insanda kalır. Mockup'lar
basit ekranlarda da korunur (Sonnet/medium), çünkü VERIFY görsel karşılaştırmayı onlardan yapar.

## Consequences

**Kazançlar:**
- En büyük ölçülmüş kalem (özellik içinde biriken bağlam, 0006'da ≈ $20) hedeflenir. Beklenti: ana oturum maliyeti
  yaklaşık yarıya, ≈ $8–10'a iner.
- 0006'daki üç arayüz bulgusunun türü (yanlış sütun, kuralla çelişen metin) BUILD'de, bir düzeltme turu, bir
  yeniden inceleme ve bir VERIFY turu doğmadan yakalanabilir. Önlenen her tur ≈ $3–4 eder; kontrolün kendisi
  ≈ $0,4–0,8.
- Kuralı yazan ile kontrol eden ayrıdır: içerik kontrolünü kendi kodunu yazan ajan değil, ayrı bir alt ajan yapar.
- Hassas alanda inceleme modeli için "küçük diff" yargısı kalkar; kural mekaniktir: hassas alanda hep Opus/high.
- Kararlar dosyaya yazılmak zorunda kaldığı için oturum bağımsız hale gelir; mobilden ya da başka makineden devam
  etmek kolaylaşır.

**Maliyetler ve riskler:**
- Her yeni oturum AGENTS.md, spec, plan ve ilgili dosyaları yeniden okur: oturum başına ≈ $1–2. 0006 düzeninde bu 4–6
  ek oturum demektir; kazancın bir kısmını yer.
- Daha çok "/clear → nerde kalmıştık" adımı: insanın her segment sonunda oturumu kendisinin kapatması gerekir. Ajan
  bunu yalnız hatırlatabilir; unutulursa politika uygulanmaz.
- Sohbette kalan ama dosyaya yazılmamış bağlam (bir tercih, bir ara gözlem) kaybolabilir; devir notunun kalitesi
  daha önemli hale gelir.
- İçerik kontrolü her arayüz BUILD'ine birkaç dakika ve ≈ $0,4–0,8 ekler; hiçbir şey yakalamadığı özelliklerde saf
  maliyettir. Sonnet, Opus QA'nın yakalayacağı bir anlam hatasını kaçırabilir — VERIFY bu yüzden aynen kalır.
- Hassas alanda metin ya da stil diff'lerinin Opus/high'da kalması tur başına ≈ $0,3 pahalıdır; bilinçli olarak
  kabul edilen bir maliyettir.
- Rakamlar tek bir özelliğin ölçümüne ve liste fiyatına dayanır; tasarruf yine bir beklentidir, ölçülmüş değil.
- Tablo modellere ve fiyatlara bağlıdır; yeni sürümlerle bakım ister.

## Alternatives considered

- **0003'ü yerinde düzeltmek.** Tek dosya, en kısa yol. Reddedildi: `docs/decisions/README.md` kabul edilmiş ADR'leri
  değiştirmeyi yasaklar; "0003 neden yetmedi" bilgisi (0006 ölçümü) kaybolurdu.
- **Yalnız farkları yazan bir 0004 (0003 Accepted kalır).** Daha kısa. Reddedildi: politikayı anlamak için iki
  dosyayı birlikte okumak gerekirdi; "altı ay sonra tek dosyadan anlaşılır" testini geçmez.
- **Yalnız her VERIFY turundan sonra yeni oturum.** Daha az kesinti. Reddedildi: 0006'da BUILD, dört review turu ve
  fix-1 aynı bağlamda birikti; bu, kalemin büyük kısmını yerinde bırakırdı.
- **Yalnız bağlam büyüyünce (ilk sıkıştırmadan sonra) bölmek.** Esnek. Reddedildi: ölçütü yoruma açık ve pahalı
  kısım sıkıştırmaya kadar zaten harcanmış olur.
- **İçerik kontrolünü BUILD ajanının kendisine yazılı listeyle yaptırmak.** Alt ajan maliyeti yok. Reddedildi: kendi
  kodunu yazan ajan kendi anlam hatasını kolay görmez; M-1 tam böyle bir hataydı ve BUILD'in kendi ölçümünden geçti.
- **Görsel VERIFY'ı Opus ile BUILD'e çekmek.** En güçlü kontrol. Reddedildi: pahalı ve VERIFY'ın işini ikinci kez
  yaptırır; bağımsız VERIFY'ın değerini de bulandırır.
- **Hassas alanda metin/stil diff'lerini Sonnet/medium'a vermek (0003'ün kuralını hassas alanda da sürdürmek).** Tur
  başına ≈ $0,3 tasarruf. Reddedildi (insan kararı, 2026-12-27): kazanç küçük; hassas alanda "küçük diff" sınırını
  her seferinde yargıyla çizmek, tek bir yanlış çizimin bedeline değmez.

## Revisit triggers

- Ardışık iki özellikte yeni oturumların yeniden okuma maliyeti, ana oturumdan sağlanan kazancı aşarsa: segment başına
  oturum gevşetilir (ör. REVIEW ve VERIFY döngüleri birleştirilir).
- Segment sonunda oturum iki özellik üst üste kapatılmazsa (politika uygulanamıyorsa): kural sadeleştirilir ya da
  ajanın devir biçimi değiştirilir.
- İçerik kontrolü iki özellik boyunca hiçbir bulgu yakalamazsa: kaldırılması değerlendirilir. Kaçırdığı türden bir
  arayüz bulgusu VERIFY'da çıkarsa: kontrolün girdisi genişletilir ya da Opus'a çıkarılır.
- Bir özellikte yine iki ya da daha fazla düzeltme turu arayüz kaynaklı çıkarsa: BUILD arayüz adımı yeniden ele alınır.
- Hassas alanda Opus/high'ın metin/stil diff'lerinde iki özellik boyunca hiçbir bulgu çıkarmaması ve bu turların
  sayısının artması: karar 4'ün (hep Opus/high) maliyeti yeniden tartılır.
- Yeni bir model ailesi çıkar ya da fiyatlar, önbellek çarpanları veya effort varsayılanları değişirse: tablo ve
  hesaplar yeniden yapılır.
- Claude Code'un oturum içi effort değişikliğinde önbelleği koruduğu doğrulanırsa: "segment başına sabit effort"
  kuralı gevşetilir.
- Kalıcı push/PR izniyle açılan bir PR'ın açılmaması gerektiği ortaya çıkarsa: madde 4 geri alınır.
- Ekip büyür ya da Mode strict olursa: oturum ve rol kuralları yeniden ele alınır.
