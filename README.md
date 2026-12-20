# company-scorecard-v2

Şirket Karnesi — teklif → iş → gelir planı → tahsilat → hedef zinciri, çok kiracılı.
Built with ANEW v2.3.2 — the rules are in AGENTS.md.

## Yerelde çalıştırma

Ön koşullar: .NET SDK 10, Node 24+, pnpm 10, Docker.

```sh
cp .env.example .env                      # POSTGRES_PASSWORD'ü doldur (docker compose okur; commit edilmez)
docker compose up -d postgres             # yerel PostgreSQL 18

# API sırları user-secrets'ta (ya da .env.example'daki adlarla ortam değişkeni olarak)
dotnet user-secrets --project src/ScoreCard.Api set ConnectionStrings:Default "<bağlantı dizesi>"
dotnet user-secrets --project src/ScoreCard.Api set Auth:SigningKey "<en az 32 bayt>"
dotnet user-secrets --project src/ScoreCard.Api set Seed:DemoPassword "<demo parolası>"

dotnet run --project src/ScoreCard.Api -- seed   # migration + iki demo kurum × dört rol (üretimde reddedilir)
dotnet run --project src/ScoreCard.Api --launch-profile https

pnpm -C web install
pnpm -C web dev                           # http://localhost:5173 — /api, API'ye proxy'lenir
```

Demo kullanıcılar: `sahip|satis|finans|izleyici@boreas.example` ve `…@egeliman.example`,
parola `Seed:DemoPassword`.

## Doğrulama

`./scripts/check --fast` (iç döngü) ve `./scripts/check` (tam sözleşme; Docker gerekir).
