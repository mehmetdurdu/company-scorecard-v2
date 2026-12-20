# ADR 0002 — ANEW selftest'inde pre-push fixture'ına yerel yama

- Status: Accepted
- Date: 2026-12-20

## Context
ANEW v2.3.2'nin `scripts/selftest`'i, pre-push hook'unu sınarken çalışma alanının ANEW dosyalarından
(`scripts/selftest --input`) bir sandbox repo kurar ve hook üzerinden `./scripts/ci`'ı çalıştırır. Bu
kopyada projenin gerçek `scripts/check.conf`'u da bulunur, ama uygulama kodu (`src/`, `web/`) bulunmaz.
Bootstrap'ten sonra gerçek adımları olan her projede `check` sandbox'ta `dotnet build` ile düşer
(`MSB1009: Project file does not exist`) ve 6 pre-push vakası kırmızıdır. Spec 0001'de yerelde ve CI'da
aynı sonuç alındı (1029 geçti / 6 düştü; review round 1, L-4; VERIFY round 1, I-3). CI'ın `doctor` işi
selftest'i ANEW dosyaları her değiştiğinde (`docs/`, `scripts/` …) çalıştırdığı için bu kırmızı sonraki
spec'lerde de tekrar eder ve `docs/git.md`'nin "CI'da `./scripts/ci` yeşil" ship şartını engeller.
Bu bir ANEW kusurudur; projenin kodundan bağımsızdır.

## Decision
`scripts/selftest`'teki `stub_selftest` yardımcısı, pre-push fixture'ında selftest'i stub'larken
`scripts/check.conf`'u da tek satırlık bir fixture conf'la (`unit [fast]: true`) değiştirir. Yama tek
yerdedir ve `# Project patch (ADR-0002)` yorumuyla işaretlidir. Hook'un davranışı (kırmızı ci pushu reddeder,
yeşil ci geçirir, alt klasördeki çalışma alanı bulunur) aynen sınanmaya devam eder; yalnız `check`'in
yargıladığı conf, projenin değil fixture'ındır.

Upstream'e bildirilecek (taslak bu ADR'nin sonunda). Upstream düzeltildiğinde `/upgrade` bu yamayı
kaldırır; o upgrade'de bu ADR `Superseded` olur.

## Verification
Yama `3300bfb` ile geldi. CI run https://github.com/mehmetdurdu/company-scorecard-v2/actions/runs/50633861584
@3300bfb: pre-push vakalarının 6'sı da geçti. İlk denemede ayrı bir vaka (`residue: a process from outside
check does not fail it`) runner'da o anda başlayan bir sistem görevi (`xfs_scrub_all`, parent init) yüzünden
düştü; ikinci denemede `selftest: 1035 passed, 0 failed`, `doctor` yeşil. Bu ikinci vaka yamadan bağımsız ve
ortamdan kaynaklı (R-03); upstream'e ayrıca bildirilmeli (aşağıda, ikinci madde).

## Consequences
- **Kazanç:** CI'ın `doctor` işi yeşile döner; ship şartı istisnasız uygulanır; ANEW'in kendi betik
  değişikliklerinin (ör. `/upgrade`) selftest kanıtı korunur.
- **Maliyet:** ANEW betiğinden kayıtlı, küçük bir sapma. `/upgrade` sırasında `scripts/selftest` çakışması
  çıkabilir; çözüm: upstream düzeltmesi varsa onu al, yoksa bu yamayı yeniden uygula.
- **Reddedilen seçenekler:** (2) doctor kırmızıyken insan onayıyla ship etmek — ship şartını deler ve her
  doc/check.conf değişikliğinde tekrar gerekir; (3) projede selftest'i kapatmak — ANEW betik
  değişikliklerinin kanıtını kaybettirir.

## Upstream bildirim taslağı (gönderim insanda)
**Başlık:** selftest: pre-push cases run the project's real check.conf in a workspace copy without application code

**Gövde:** After bootstrap, `scripts/check.conf` holds real steps (e.g. `dotnet build ScoreCard.slnx`). The
pre-push cases in `scripts/selftest` (host-neutral section: "a green ci lets the push through", "a workspace
in a subfolder of the repository is found", "another project's scripts/ci sorting first is not taken")
build their repositories from the selftest input only, so `check` fails there (`MSB1009: Project file does
not exist`) and 6 cases fail on every project with real check steps — on CI whenever ANEW files change.
Suggested fix: `stub_selftest` (or the fixture setup) also writes a fixture `scripts/check.conf`
(e.g. `unit [fast]: true`), so these cases judge the hook, not the project's toolchain.

**İkinci madde (aynı bildirime eklenebilir):** `residue: a process from outside check does not fail it` is
flaky on GitHub-hosted Ubuntu runners: an OS timer job started during the run (`/usr/sbin/xfs_scrub_all`,
reparented to init) was attributed as a survivor of check. Attribution of processes whose parent is init
(pid 1) as check's survivors seems too eager.
