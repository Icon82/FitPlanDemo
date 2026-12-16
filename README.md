# FitPlan Demo · gestionale per nutrizionisti e personal trainer

Un gestionale completo e funzionante per chi segue clienti su alimentazione e allenamento: il professionista
prepara piani alimentari e schede, il cliente li segue e registra pasti, allenamenti e misure, entrambi vedono
i progressi in grafico.

**Stack:** ASP.NET Core 10 LTS (Minimal API) · Entity Framework Core · SQLite · JWT con ruoli · React 19 + TypeScript (Vite) · xUnit · Docker · GitHub Actions

> **Demo con dati di fantasia.** Persone, misure e piani sono inventati e i valori nutrizionali degli alimenti sono
> indicativi. Nulla di quanto mostrato costituisce consiglio medico, nutrizionale o sportivo.

![Dashboard del professionista](docs/screenshots/dashboard.png)

## Prova la demo

**👉 [Apri la demo online](https://fitplan-demo.onrender.com/)**: ospitata sul piano gratuito di Render, dopo un periodo
senza visite si sospende e la prima apertura può richiedere circa un minuto.

Nella pagina di accesso basta un clic su uno dei due profili. La password di tutti gli utenti demo è `Demo123!`.

| Profilo | Email | Cosa può fare |
|---|---|---|
| Professionista | `coach@demo.it` | Segue sei clienti: dashboard con avvisi, profili, piani alimentari, schede, banca dati alimenti ed esercizi |
| Cliente | `cliente@demo.it` | Vede piano e scheda, registra pasti, allenamenti e misure, consulta i propri grafici |

Altri profili: `sara.conti@demo.it`, `giorgio.esposito@demo.it` (clienti) e `marco.rinaldi@demo.it`
(un secondo professionista con clienti propri, utile per verificare che gli studi non si vedano tra loro).

I dati tornano allo stato iniziale **ogni notte alle 03:00** (ora italiana). Le date sono relative al momento del
ripristino, quindi la demo mostra sempre progressi "fino a oggi".

## Funzionalità

- **Fabbisogno stimato** con Mifflin-St Jeor, o Katch-McArdle quando è nota la massa grassa, moltiplicato per il
  livello di attività; deficit del 20% per il dimagrimento, surplus del 10% per la massa, mai sotto il metabolismo basale.
  Proposta di ripartizione in proteine (g/kg), grassi e carboidrati.
- **Obiettivo che segue l'allenamento:** nei giorni con una seduta registrata l'obiettivo del diario sale del dispendio
  stimato (durata × fatica percepita), soprattutto in carboidrati.
- **Piani alimentari** per pasto con calcolo in tempo reale di calorie e macronutrienti rispetto agli obiettivi, versioni
  e storico dei piani, note per il cliente.
- **Banca dati alimenti** (valori per 100 g) più gli alimenti personalizzati dello studio, visibili solo ai suoi clienti.
- **Diario alimentare** del cliente con il pulsante "come da piano" che copia un pasto in un clic, e grafico giorno per
  giorno delle calorie assunte rispetto all'obiettivo di ogni giorno.
- **Schede di allenamento** a giorni (serie, ripetizioni, carico, recupero, note) con libreria di esercizi; il registro
  della seduta si precompila con i carichi dell'ultima volta.
- **Progressi:** peso con linea dell'obiettivo, circonferenza vita, massa grassa, carico migliore e massimale stimato
  (formula di Epley) per ogni esercizio.
- **Dashboard del professionista** con gli avvisi sui clienti da seguire: nessuna registrazione da giorni, allenamenti
  sotto la scheda, calorie lontane dall'obiettivo, piano o scheda mancanti.
- **API REST documentata** con Swagger su `/swagger`, health check su `/health`.

| Piano alimentare | Scheda e progressi sui carichi |
|---|---|
| ![Piano alimentare](docs/screenshots/piano-alimentare.png) | ![Allenamento](docs/screenshots/allenamento.png) |

| Diario del cliente | Misure e progressi |
|---|---|
| ![Diario](docs/screenshots/diario-cliente.png) | ![Progressi](docs/screenshots/progressi.png) |

## Architettura

```mermaid
flowchart LR
  B[Browser<br/>React + TypeScript] -- "JSON + JWT" --> API
  subgraph API[ASP.NET Core 10]
    E[Minimal API<br/>endpoint + validazione] --> G[AccessGuard<br/>chi vede cosa]
    G --> S[Servizi<br/>Clienti, Nutrizione, Allenamento]
    S --> D[(EF Core<br/>SQLite)]
    R[NightlyResetService] --> D
  end
```

```
src/FitPlan.Api
├── Domain/        entità e calcoli puri (fabbisogno, dispendio, 1RM)
├── Data/          DbContext, banche dati iniziali e dati di esempio (DemoSeeder)
├── Auth/          JWT, hash password (PBKDF2), policy per ruolo
├── Services/      AccessGuard, clienti e dashboard, nutrizione, allenamento, reset notturno
├── Endpoints/     Minimal API, DTO e validazione (anche negli elenchi annidati)
└── wwwroot/       build del frontend (generata, non in git)
web/               frontend React + TypeScript (Vite), grafici SVG senza librerie
tests/             xUnit: calcoli, API, sicurezza
```

Il frontend è una SPA con routing a hash; in produzione la serve lo stesso container dell'API, quindi non serve CORS
tra i due. Tutte le regole di accesso sono nel server: l'interfaccia si adatta al ruolo solo per comodità.

## Sicurezza

- **Isolamento dei dati:** ogni richiesta su un cliente passa da `AccessGuard`; il professionista vede solo i propri
  clienti, il cliente solo sé stesso. A chi non ha accesso si risponde 404, così non si scopre se un cliente esiste.
  Alimenti ed esercizi personalizzati di uno studio non sono utilizzabili da altri.
- **JWT HS256** con chiave generata da Render (`Jwt__Key`): fuori dallo sviluppo l'app non parte con la chiave
  pubblicata nel repository. Il token vale finché l'utente esiste, è attivo e ha lo stesso ruolo.
- **Password** con PBKDF2 (ASP.NET Core Identity); tempi di login uguali anche per email inesistenti.
- **Rate limiting** su login, scritture e ripristino della demo; body delle richieste limitato a 64 KB; limiti sulle
  quantità (clienti, piani, voci del diario) perché la demo è pubblica.
- **Header di sicurezza** e Content Security Policy senza script inline; enum accettati solo come testo.
- **Dipendenze** controllate in CI (`dotnet list package --vulnerable`, `npm audit`) e aggiornate da Dependabot.
- I test di sicurezza sono in [`tests/FitPlan.Tests/SecurityTests.cs`](tests/FitPlan.Tests/SecurityTests.cs).

## Avvio in locale

Servono .NET 10 SDK e Node.js 22.

```bash
cd web && npm ci && npm run build && cd ..      # compila il frontend in src/FitPlan.Api/wwwroot
dotnet run --project src/FitPlan.Api            # http://localhost:5280
```

Per lavorare sul frontend: `dotnet run --project src/FitPlan.Api` e in un altro terminale `cd web && npm run dev`
(http://localhost:5173, le chiamate `/api` vanno al backend).

Con Docker:

```bash
docker compose up --build                       # http://localhost:8080
```

Test:

```bash
dotnet test
```

## Pubblicazione su Render

1. Su [render.com](https://render.com): **New › Blueprint** e scegliere questo repository.
2. Render legge [`render.yaml`](render.yaml), costruisce l'immagine Docker e genera una `Jwt__Key` casuale.
3. Non serve altro: il database SQLite si crea all'avvio con i dati di esempio.

Sul piano gratuito il disco non è persistente: a ogni riavvio la demo riparte dai dati iniziali, che per una demo è
il comportamento voluto.

## Licenza

MIT. Vedi [LICENSE](LICENSE).
