# ArrowChasing — Clean-Machine Execution Guide

This guide runs the **single-machine development slice** and its tests. The API and React frontend run as two local processes. No database, message broker, or external service is required.

## 1. Install prerequisites

- **.NET 10 SDK**: https://dotnet.microsoft.com/download/dotnet/10.0
- **Node.js and npm**: https://nodejs.org/ (use a supported current Node.js version; Node 24 was used during development)
- **Git**: https://git-scm.com/downloads (only needed to clone the repository)
- A modern browser

Verify in a terminal:

```bash
dotnet --version
node --version
npm --version
```

Expected: each command prints a version; the .NET SDK version starts with `10.`.

## 2. Get the source

```bash
git clone https://github.com/mojtaba-setoodeh/ArrowChasing.git
cd ArrowChasing
```

**Private repository:** The reviewer must accept the GitHub collaborator invitation and authenticate before cloning.

## 3. Trust the local HTTPS development certificate

The frontend is configured to connect to the backend at `https://localhost:7194`. On a new development machine, run:

```bash
dotnet dev-certs https --trust
```

Follow the operating system's trust prompt. This is for **local development only**.

## 4. Start the backend (terminal 1)

From the repository root:

```bash
dotnet restore ArrowChasing.slnx
dotnet build ArrowChasing.slnx
dotnet run --project ArrowChasing.Api --launch-profile https
```

Expected: restore/build complete without errors; ASP.NET Core reports that it is listening on `https://localhost:7194` (and possibly `http://localhost:5053`). Keep this terminal running.

Open **https://localhost:7194/swagger**. Expected: Swagger UI loads and shows the available REST endpoints. If the browser reports a certificate problem, revisit step 3.

## 5. Start the frontend (terminal 2)

From the repository root:

```bash
cd arrow-chasing-client
npm ci
npm run dev
```

Expected: Vite reports a local development URL, typically **http://localhost:5173**. Open the URL in a browser. The game board should show 25 blocks, a moving arrow, and updating multipliers.

**Windows PowerShell:** If `npm.ps1` is blocked by execution policy, use `npm.cmd ci` and `npm.cmd run dev`.

If Vite selects a different port, or the backend ports change, the frontend SignalR URL and backend CORS configuration must be aligned. The supplied development configuration is intended for ports 5173 and 7194.

## 6. Verify the game manually

1. Open the frontend in **two browser windows**. Both should display the same shared arrow movement (subject to network/rendering delay).
2. Enter a total stake, select one or more blocks, and place a bet.
3. Confirm that the bet appears with the **locked multiplier** captured by the server; subsequent live tile multiplier changes must not alter the locked value.
4. Watch subsequent arrow movements. Selected blocks that are visited win; unresolved selections lose at expiration.
5. Confirm that the displayed payout is the server-calculated result, based on the stake allocated to winning selections and their locked multipliers.
6. Refresh the page. The client should attempt to restore bets from stored IDs while those bets still exist on the backend.

**Expected timing:** The default bet expiration is after **10 subsequent arrow movements**, not a fixed number of seconds. The server may settle a bet earlier if all its selections are resolved. Settled records become eligible for cleanup after **5 minutes** by default; cleanup may occur slightly later.

## 7. Run tests

From the **repository root**, in a new terminal (the API does not need to be running for the test command):

```bash
dotnet test ArrowChasing.slnx
```

Expected: the unit and integration test projects execute and the command reports **Passed** with **0 failed tests**. The exact test count depends on the checked-in version.

To build the frontend for production:

```bash
cd arrow-chasing-client
npm ci
npm run build
```

Expected: TypeScript/Vite complete without errors and generate the `dist/` directory. The `dist/` directory is intentionally excluded from Git.

## 8. Configuration and limitations

Game settings are defined in `ArrowChasing.Api/appsettings.json`:

```json
{
  "GameSettings": {
    "BetExpirationMovements": 10,
    "SettledBetRetentionMinutes": 5
  }
}
```

- The backend stores the board and bets **in memory**. Restarting the API resets the game and loses existing bets.
- The frontend uses browser `sessionStorage` for bet IDs; it is not durable backend storage.
- The game is intended to run with **one backend instance**. Do not run multiple independent replicas and expect a shared state.
- This is a technical assessment prototype, **not a real-money production service**.

## 9. Troubleshooting

| Symptom | Check |
| --- | --- |
| `dotnet` command not found | Install .NET 10 SDK and reopen the terminal |
| HTTPS certificate warning or failed SignalR connection | Run `dotnet dev-certs https --trust`; confirm API is listening on 7194 |
| Frontend loads but shows no live updates | Start the API first; check browser developer console, SignalR URL, and CORS origin |
| `npm` blocked in PowerShell | Use `npm.cmd` instead |
| Port already in use | Stop the conflicting process; if changing ports, update the frontend connection URL and API CORS configuration |
| Bet not restored after a backend restart | Expected for this in-memory implementation; place a new bet |
| Cannot clone private repository | Accept the collaborator invitation and sign in to the invited GitHub account |

For the design and production roadmap, see [ARCHITECTURE.md](ARCHITECTURE.md). For AI usage and engineering standards, see [AI_ENGINEERING.md](AI_ENGINEERING.md).
