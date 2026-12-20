# Backlog — deferred findings

Findings triaged as **defer**: real, but fixed later by decision (`workflows/feature-development.md`,
step 7) — a human's, or `auto` by the Approvals rule (a Low/Info finding still reported after
fix-2 lands here with `Deferred by: auto`). Nothing lands here without that decision; noise is rejected in the triage record, not parked here.

- A criterion moved out at the ship gate (R-08, `→ moved to B-<n>`) lands here too, by the
  human's ship decision; the entry names the spec and criterion.
- One entry per finding, newest last. Delete the entry in the commit of the work that closes it.
- An entry that grows into new behavior becomes a spec (`specs/active/`), not a fix.

<!-- Format (labels stay English):
- **B-<n>** — <finding, one line> — Source: spec <NNNN>, review round <n> (<file:line>) — Severity: <…>
  — Recommendation: <the reviewer's action> — Deferred by: <name, or auto>, <YYYY-MM-DD>, <why>
  A decision deferred at bootstrap (its REPORT) uses Source: bootstrap <YYYY-MM-DD>.
-->

- **B-1** — Tahakkuk (hak ediş) esası: gerçekleşme metriği nakit yerine tahakkuk olabilsin (hizmet şirketleri) — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 nakit esası; pilot talep ederse kurum parametresi olarak spec'e dönüşür — Deferred by: MehmetDurdu25, 2026-12-20, pilot geri bildirimi belirleyecek
- **B-2** — Ay kapanışı kilidi: geçmiş dönem düzeltmesini kilitleme seçeneği — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 kilitsiz + EventLog "geçmiş dönem düzeltmesi" (BR-12); pilot sonrası yeniden değerlendir — Deferred by: MehmetDurdu25, 2026-12-20, pilot geri bildirimi belirleyecek
- **B-3** — Ek hedef metrikleri: yeni iş sayısı, marj, tahsilat oranı — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 yalnız tahsil edilen gelir; metrik soyutlaması genişlemeye açık tutulur — Deferred by: MehmetDurdu25, 2026-12-20, v1 kapsamı dışında
- **B-4** — Brüt (KDV dahil) gösterim tercihi — Source: bootstrap 2026-12-20 (brief §12) — Severity: —
  — Recommendation: v1 yalnız KDV hariç (BR-13); talep olursa kurum gösterim parametresi — Deferred by: MehmetDurdu25, 2026-12-20, muhasebe ayrımıyla tutarlılık
