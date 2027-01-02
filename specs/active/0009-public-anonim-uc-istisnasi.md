# Spec 0009 — Public teklif uçları için anonim erişim ve mesaj istisnası (mini)

- Status: Approved
- Mode: lite
- Plan: `specs/plans/0009-plan.md`
- Re-approved: MehmetDurdu25, 2027-01-02 — CB-3 ölçüm cümlesi (c383d97, plan check round 1 M-1); kayıt tabanı plan 0009'un `Approved by / on` değeri (docs/commands.md:192-204)
- Self-critique: done (G1–G4, MehmetDurdu25, 2027-01-02 — önerildiği gibi kabul)
- Sensitive area: Public teklif bağlantısı; Tenant izolasyonu ve RBAC
- Source: spec 0008, plan check round 2, M-1 (MehmetDurdu25, 2027-01-02)
- Design: none — kullanıcı arayüzü yok
- Supersedes: 0001/AC-6 (anonim uç izin listesi), 0001/AC-11 (mesaj kuralı kanıtı, `Messages_AreAuthorizedRequests`)

## Intent

Spec 0008 müşterinin giriş yapmadan teklifi görüp karar verdiği üç public uç getiriyor. Bugün "kimlik gerektiren her işlev
kimliksiz çağrıda reddedilir" kuralı (0001/AC-6) anonim uçları birebir iki auth ucuyla sınırlıyor ve her uygulama mesajının
rol denetiminden (RBAC) geçmesini istiyor. Bu değişiklik, `docs/security.md`'nin izin verdiği tek istisnayı — `ScoreCard.PublicQuotes`
modülündeki public uçlar — adıyla ve sayısıyla tanımlar; geri kalan her şeyde varsayılan reddet aynen kalır.

## Changed behavior
- [ ] CB-1 — Kimliksiz çağrıya açık uçlar birebir şunlardır: `POST /api/auth/login`, `POST /api/auth/refresh`,
  `GET /public/quote`, `POST /public/quote/approve`, `POST /public/quote/change-request`; listede olmayan bir anonim uç ya da
  listedeki bir ucun eksikliği testi kırar.
- [ ] CB-2 — Üç `/public` ucu yalnız `ScoreCard.PublicQuotes` modülünde tanımlıdır ve kimlik bilgisi (JWT) istemez; geçerli bir
  bağlantı token'ı olmadan çağrıldıklarında "Bu bağlantı geçerli değil" (spec 0008 P-6) döner, hiçbir veri göstermez. Kanıt spec 0008'in P-6
  testiyle aynıdır (tabloda aynı test adı; ayrı test yazılmaz — G4).
- [ ] CB-3 — Rol denetiminden geçmeyen uygulama mesajları birebir üç tiptir: `GetQuoteForToken`, `ApproveQuoteViaToken`,
  `RequestChangeViaToken` (`IPublicRequest`); her mesaj `IAuthorizedRequest` ya da `IPublicRequest`'in tam birini uygular;
  `IPublicRequest` başka bir tipte bulunursa ya da iç API (`ScoreCard.Api`) bir `IPublicRequest` gönderirse test kırılır. Ölçüm: mimari test, `ScoreCard.Api`
  derlemesinin elle yazılmış hiçbir tipinin bir `IPublicRequest` tipine bağımlı olmadığını denetler (G1). Mediator'ın kaynak
  üreticisinin Api'de ürettiği dağıtıcı kod hariçtir: her mesaja başvurur ama mesaj göndermez; dışlamanın kör olmadığı pozitif
  kontrolle gösterilir (plan check round 1, M-1).
- [ ] CB-4 — Bir `IPublicRequest`, public kapsam (token'dan çözülen kiracı) boşken ya da etkin kiracı (spec 0008 R1) boşken
  işlenmez: `public-link/invalid` döner, handler çağrılmaz; çağıranın geçerli bir JWT'si olması bu kuralı gevşetmez.

## Preserved behavior
- [ ] PB-1 — CB-1 listesi dışındaki her uç kimliksiz çağrıda 401 döner (0001/AC-6'nın geri kalanı aynen).
- [ ] PB-2 — CB-3'teki üç tip dışındaki her uygulama mesajı `IAuthorizedRequest`'tir; rol ve kiracı denetimi (pipeline: doğrulama → RBAC →
  tenant) değişmez.
- [ ] PB-3 — Giriş yapmamış kullanıcı karneye gitmek isterse giriş ekranına yönlendirilir; bu yönlendirmenin istisnaları yalnız giriş
  ekranının kendisi (`/giris`) ve `/t` public sayfasıdır; `/t` iç ekranlara erişim vermez. Kanıt router testidir:
  giriş yapmamış kullanıcı `/t` adresinde giriş ekranına yönlenmez, `/` (karne) adresinde yönlenir (G3).
- [ ] PB-4 — Bir public uç, geçerli bir bağlantı token'ıyla bile hiçbir iç uca (`/api/...`) yetki vermez: `X-Public-Token` başlığında
  geçerli bir token taşıyan ama JWT'si olmayan bir `/api/...` isteği 401 döner (G2).

## Out of scope
Public uçların kendi davranışı (görüntüleme, onay, değişiklik isteği, rate limit, olay kaydı) — spec 0008'dir. Yeni kimlik
doğrulama şeması, API anahtarı, CORS değişikliği. Teslim: bu mini-spec spec 0008 ile aynı dalda ve aynı pull request'te
ilerler, çünkü listedeki üç uç 0008'in BUILD'inde doğar; uç yokken listeye eklemek birebir testi kırar (0008 planı, R5).

## Definition of Done
- [ ] `scripts/check` green
- [ ] Independent review done; real findings fixed, noise rejected with written rationale, deferred ones in `specs/backlog.md`
- [ ] Criterion ↔ evidence table complete for CB-* **and** PB-* (UI: yeni ekran yok, PB-3'ün kanıtı router testidir; ekran görüntüsü gerekmez — G3)
- [ ] Spec moved to `specs/done/` (immutable there)
