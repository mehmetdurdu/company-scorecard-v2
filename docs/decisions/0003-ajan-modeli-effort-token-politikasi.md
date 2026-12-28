# ADR 0003 — Ajan modeli, düşünme seviyesi (effort) ve token maliyeti politikası

- Status: Superseded by ADR-0004
- Date: 2026-12-27

## Context

Proje tek kişiyle, ANEW lite mode ve `Approvals: auto` ile yürüyor; hassas alanlarda (para, tenant/RBAC, kimlik,
public bağlantı) bütün kapılar insanda. Her özellik ANALYZE → PLAN → BUILD → REVIEW → VERIFY zincirinden, inceleme ve
QA bağımsız alt ajanlarla geçiyor (AGENTS.md kural 3). Kalite bu zincirden geliyor; maliyet de.

Spec 0005'te (Tahsilat) maliyetin büyük kısmı üç kaynaktan geldi:

1. **Biriken bağlam.** Aynı sohbet 0004'ten beri sürdü; her mesajda — tek kelimelik bir kapı onayında bile — özetler ve
   alt ajan raporları yeniden işlendi.
2. **Önlenebilir düzeltme turları.** VERIFY round 1'in M-2'si (masaüstünde yığılan plan tablosu) ve onun düzeltmesinin
   doğurduğu review round 3 L-1'i (dar ekranda daralan düğme), arayüz BUILD sırasında 360/1280/1440 px'te ölçülmediği
   için çıktı. Her tur yeni bir tam denetim, yeniden inceleme ve VERIFY demekti; o turlardaki inceleme ve QA ajanları
   toplam ~450 bin token harcadı.
3. **Bağlamını taşıyan reviewer.** Reviewer `SendMessage` ile devam ettirildiği için 4 satırlık bir CSS diff'inin
   yeniden incelemesi ~160 bin token tuttu.

Model fiyatları (2026-12-27, platform.claude.com/docs/en/models/overview, MTok başına girdi/çıktı): Fable 5.2 $8/$40,
Opus 5.6 ve 5.5 $4/$20, Sonnet 5.6 $2/$10, Haiku 5.5 $0,10'dan/$0,50'den. Düşünme derinliği "effort" ile yönetilir
(platform.claude.com/docs/en/build-with-claude/effort): effort yalnız düşünmeyi değil bütün çıktı token'larını etkiler;
Opus 5.5/5.6 ve Sonnet 5.6 varsayılanı `medium`; `low` işini daha az denetler, aramayı ya da bir kontrolü atlayabilir;
`max` çoğu işte küçük kazanç için çok token harcar; konuşmanın ortasında effort değiştirmek önbelleği geçersiz
kılabilir. Hedef: kaliteyi (hassas alan kapıları, bağımsız doğrulama, kasıtlı bozmalar) değiştirmeden maliyeti
düşürmek.

## Decision

Üç katmanlı bir politika uygularız: (1) her özellik SHIP'ten sonra yeni oturumda başlar; (2) israfı kaynağında önleriz
— arayüz BUILD'de ölçülür, küçük düzeltme diff'leri yeni ve dar bir reviewer'a gider, plan check'ten önce plan kendi
listesine göre gözden geçirilir, alt ajan raporları kısadır; (3) işler aşağıdaki model × effort tablosuyla dağıtılır.
Ayrıca bir kapının doğal mekanik devamı ayrıca onay istemez; kapılar ve mockup'lar aynen kalır.

**1. Oturum disiplini.** Bir özellik SHIP'e ulaşınca oturum kapanır (`/clear`); sonraki iş yeni oturumda "nerde
kalmıştık" ile `scripts/status` ve dosyalardan devam eder. Effort her aşamanın başında seçilir ve aşama boyunca
oynatılmaz.

**2. İsrafı önleme.**
- Arayüz değiştiren her BUILD adımı, teslimden önce gerçek CSS ile 360, 1280 ve 1440 px'te ölçülür (taşma, yığılma
  eşiği, 44 px hedefler). Bu ölçüm VERIFY'ın yerini tutmaz; bulguyu VERIFY'a varmadan yakalamak içindir.
- Bir düzeltme turunun diff'i küçük ve iş mantığına dokunmuyorsa (stil, test düzeni, metin) yeniden inceleme, önceki
  reviewer'ı devam ettirerek değil, yalnız diff, bulgu ve ilgili spec maddesiyle başlatılan yeni bir reviewer'la yapılır.
  Para, tenant, yetki ya da eşzamanlılık koduna dokunan düzeltme diff'leri "küçük" sayılmaz.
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
| REVIEW (hassas alan; ilk inceleme ve mantığa dokunan düzeltmeler) | Opus | high |
| Küçük düzeltme diff'lerinin yeniden incelemesi | Sonnet | medium |
| VERIFY — kriter tablosu, kasıtlı bozmalar, kanıt değerlendirmesi | Opus | high |
| VERIFY — uygulamayı başlatma, ölçüm, ekran görüntüsü | Sonnet | medium |
| Mockup artboard'ları | Sonnet | medium |
| Kod ve dosya araması | Haiku ya da Sonnet | low–medium |

Hiçbir aşamada `max` ve `xhigh` kullanılmaz; kalite taşıyan işlerde (inceleme, VERIFY değerlendirmesi, hassas BUILD)
`low` kullanılmaz. Hassas alan dışındaki küçük özelliklerde REVIEW ve VERIFY Sonnet/medium ile yapılabilir. Fable,
Opus'un aynı sorunda tekrar tekrar takıldığı tek bir iş için, insan isterse kullanılır. Ana oturumun modelini ve
effort'unu insan seçer; alt ajanlara model ve effort her çağrıda bu tabloya göre verilir.

**4. Kapı sonrası mekanik adımlar.** İnsan bir kapıyı onaylayınca o kapının doğal devamı ayrıca sorulmaz: "triyaj
onaylandı" → onaylanan düzeltmeler, denetimler ve kuralın istediği yeniden inceleme; "VERIFY temiz" → dalın push'u ve
PR'ın açılması (taslak değil, SHIP kapısını bekleyen). Bu, push ve PR için kalıcı bir izindir. Kapıların kendisi —
spec onayı, hassas alanda plan onayı ve triyaj, SHIP — ve birleştirme insanda kalır. Mockup'lar basit ekranlarda da
korunur (Sonnet/medium ile üretilir), çünkü VERIFY görsel karşılaştırmayı onlardan yapar.

## Consequences

**Kazançlar:**
- En büyük iki kalem — biriken bağlam ve önlenebilir düzeltme turları — model kalitesinden ödün vermeden düşer.
- Mekanik işler (ekran görüntüsü, ölçüm, dar diff, mockup) Opus'un yarı fiyatına ve gereğinden derin düşünmeden
  yapılır.
- Kalite taşıyan bütün yargılar (spec boşlukları, plan, hassas kod, inceleme, kanıt değerlendirmesi) Opus/high'da
  kalır; hassas alan kapıları ve bağımsız doğrulama değişmez.
- Kapı sonrası onay turları azalır; insan yalnız gerçek kararları verir.
- Politika yazılı olduğu için yeni oturumda kaybolmaz.

**Maliyetler ve riskler:**
- Sonnet'e verilen dar bir inceleme ya da ölçüm, Opus'un yakalayacağı bir şeyi kaçırabilir; "küçük diff" sınırı yargı
  ister ve yanlış çizilebilir.
- Yeni oturum, sohbette kalan ama dosyaya yazılmamış bağlamı (ör. henüz kaydedilmemiş bir tercih) kaybettirir; bu
  yüzden kararların dosyaya yazılması daha da önemli hale gelir.
- BUILD'deki ölçüm adımı her arayüz değişikliğine birkaç dakika ve bir miktar token ekler.
- Push ve PR'ın kalıcı izne bağlanması, temiz VERIFY'dan sonra insanın PR açılmadan önceki son bakışını kaldırır;
  birleştirme yine insanda olduğu için geri alınabilir bir adımdır.
- Tablo modellere ve fiyatlara bağlıdır; yeni sürümlerle bakım ister.
- Tasarruf ölçülmüş bir sayı değil, 0005 gözlemine dayanan bir beklentidir.

## Alternatives considered

- **Yalnız model × effort tablosu.** Basit; ama maliyetin en büyük iki kaynağına (bağlam, düzeltme turları) dokunmaz.
  Model inmesi kalite riskini alırken kazancı sınırlı kalırdı.
- **Hep Opus/high, yalnız oturum disiplini.** Kalite riski en düşük seçenek; ama ekran görüntüsü ve dar diff gibi işlere
  gereğinden pahalı model ve derin düşünme harcar, maliyet hedefini yarım bırakır.
- **Yazmadan sohbette uygulamak.** Sıfır belge maliyeti; ama yeni oturumda unutulur ve tam da önerilen "her özellikten
  sonra yeni oturum" kuralıyla çelişir.
- **Basit ekranlarda mockup'ı atlamak.** Brief Hedefler ve Giderler için mockup gerekmediğini söylüyor; ama VERIFY'ın
  görsel karşılaştırma dayanağı kalkar. Kalite şartı nedeniyle reddedildi; maliyet Sonnet ile düşürüldü.
- **Kapı sonrası her adımı ayrıca sormak (bugünkü pratik).** En çok kontrol; ama her onay tam bir mesaj turu demek ve
  çoğu zaman insan zaten onaylanmış kararın mekanik devamını onaylıyor.

## Revisit triggers

- Sonnet'e verilen bir iş (dar inceleme, ölçüm) bir hatayı kaçırır ve hata sonraki bir aşamada yakalanırsa: o iş türü
  Opus'a döner.
- Bir özellikte iki ya da daha fazla düzeltme turu arayüz kaynaklı çıkarsa: BUILD ölçüm adımı genişletilir.
- Yeni bir model ailesi çıkar ya da fiyatlar ve effort varsayılanları değişirse: tablo yeniden değerlendirilir.
- Claude Code'un oturum içi effort değişikliğinde önbelleği koruduğu doğrulanırsa: "aşama başına sabit effort" kuralı
  gevşetilir.
- Kalıcı push/PR izniyle açılan bir PR'ın açılmaması gerektiği ortaya çıkarsa: 4. madde geri alınır.
- Ekip büyür ya da Mode strict olursa: oturum ve rol kuralları yeniden ele alınır.
