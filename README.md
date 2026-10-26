# ArrowChasing

A real-time betting game built with **ASP.NET Core (.NET 10)**, **React**, and **TypeScript**. Players select blocks on a 5 × 5 grid, place a stake, and follow a moving arrow while the server calculates bet outcomes.


## Assessment documentation

- [Architecture note and technical roadmap](ARCHITECTURE.md) — scaling, failures, trade-offs, risks, and leadership priorities.
- [Clean-machine execution guide](EXECUTION_GUIDE.md) — prerequisites, commands, expected behavior, tests, and troubleshooting.
- [AI engineering note](AI_ENGINEERING.md) — AI-assisted development and team review standards.

**Backend stack choice:** The assignment prefers Java/JVM, but this slice uses C# / ASP.NET Core because it is my strongest backend stack. This let me spend the assessment time on the game rules, concurrency, tests, and a working end-to-end implementation. The frontend uses React and TypeScript as requested.

## Features

- Live 5 × 5 game board with a moving arrow and changing block multipliers
- Real-time updates delivered through **SignalR**
- Bet placement across one or more selected blocks
- Equal allocation of the total stake across selected blocks
- Multipliers locked when a bet is placed
- Server-side bet evaluation and payout calculation
- Restoration of bet history within the browser tab after a refresh, while the server still retains those bets
- Configurable bet expiration and settled-bet retention
- Automatic cleanup of old settled bets
- REST API documentation and testing through **Swagger UI**
- Unit and integration tests

## Technology stack

| Layer | Technology |
| --- | --- |
| Backend | C#, ASP.NET Core, .NET 10 |
| Real-time communication | ASP.NET Core SignalR |
| Frontend | React, TypeScript, Vite |
| API documentation | OpenAPI and Swagger UI |
| Tests | .NET unit and integration test projects |

## Solution structure

```text
ArrowChasing/
├── ArrowChasing.Api/              # HTTP API, SignalR hub, hosted services
├── ArrowChasing.Core/             # Game engine and domain logic
├── ArrowChasing.UnitTests/        # Unit tests
├── ArrowChasing.IntegrationTests/ # Integration tests
└── arrow-chasing-client/          # React + TypeScript frontend
```


## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Node.js](https://nodejs.org/) and npm
- A modern web browser

## Getting started

### 1. Run the backend

From the repository root, run:

```bash
dotnet restore
dotnet build
dotnet run --project ArrowChasing.Api --launch-profile https
```

With the provided development launch settings, the API is available at:

- HTTPS: `https://localhost:7194`
- HTTP: `http://localhost:5053`
- Swagger UI: `https://localhost:7194/swagger`

If your local launch settings use different ports, adjust the frontend's SignalR endpoint and the backend's CORS configuration accordingly.

### 2. Run the frontend

Open a second terminal:

```bash
cd arrow-chasing-client
npm install
npm run dev
```

Open the URL printed by Vite (typically `http://localhost:5173`).

**Windows PowerShell:** If script execution policy prevents `npm` from running, use `npm.cmd install` and `npm.cmd run dev` instead.

### 3. Play

1. Select one or more blocks on the board.
2. Enter a total stake.
3. Place the bet.
4. Watch the arrow move and multipliers update in real time.
5. Review the outcome and payout when the bet settles.

## Game rules

- The board contains **25 blocks** arranged in a **5 × 5 grid**.
- The arrow moves to a randomly selected block; movement is not limited to neighboring blocks.
- Block multipliers update independently of arrow movements.
- A bet can include multiple distinct blocks.
- The total stake is split equally across the selected blocks, with monetary allocation handled by the backend.
- Each selection captures its multiplier at the moment the bet is accepted.
- Bets are evaluated against subsequent arrow movements and expire after a configured number of movements (10 by default).
- Individual selections can be pending, won, or lost; the server determines the payout.
- A bet may settle before expiration once all its selections have been resolved.

The **backend is authoritative** for game state, bet evaluation, and payouts. The frontend displays updates received from the server.

## Configuration

The backend's `appsettings.json` contains the following game settings:

```json
{
  "GameSettings": {
    "BetExpirationMovements": 10,
    "SettledBetRetentionMinutes": 5
  }
}
```

| Setting | Description |
| --- | --- |
| `BetExpirationMovements` | Number of arrow movements after which a bet expires |
| `SettledBetRetentionMinutes` | How long settled bets remain eligible for retrieval before cleanup |

Both values must be positive. The cleanup service removes expired settled-bet records on its next cleanup cycle, so removal may not happen at the exact retention boundary.

## API and real-time updates

The REST API supports placing bets and retrieving their status. In development, open **Swagger UI** at:

```text
https://localhost:7194/swagger
```

The frontend uses the SignalR hub at:

```text
https://localhost:7194/gamehub
```

SignalR events include:

| Event | Purpose |
| --- | --- |
| `InitialGameState` | Initial arrow position and board state when a client connects |
| `ArrowMoved` | Notification that the arrow position changed |
| `MultipliersUpdated` | Notification that block multipliers changed |

## Tests

Run all .NET tests from the repository root:

```bash
dotnet test
```

To verify the frontend production build:

```bash
cd arrow-chasing-client
npm run build
```

The unit tests create fresh game-engine instances with explicit configuration values, making the behavior independently testable.

## Implementation notes and limitations

- **In-memory state:** The game engine and bets are stored in server memory. Restarting the backend resets the game and clears bets; there is no database persistence.
- **Browser session storage:** The frontend stores bet IDs in `sessionStorage` to restore their status after refreshing the page. These IDs are not a substitute for backend persistence, and a backend restart invalidates the previous state.
- **Single backend instance:** The in-memory game state is designed for a single running backend instance rather than a distributed deployment.
- **Development configuration:** The documented local ports and CORS settings are intended for local development. Production deployment would require environment-specific configuration.

## Design overview

- **Core layer:** Encapsulates game rules, movement, bet lifecycle, and payout logic.
- **API layer:** Exposes REST endpoints and the SignalR hub.
- **Hosted services:** Advance the game, update multipliers, and clean up settled bets.
- **Frontend:** Renders the game, handles user interaction, and reacts to real-time server messages.

This separation keeps game rules on the server and allows them to be tested without running the browser UI.
