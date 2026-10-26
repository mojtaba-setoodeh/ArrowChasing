# ArrowChasing — Architecture and Technical Roadmap

## Scope and architectural decisions

ArrowChasing is a working, single-instance slice of a continuous shared multiplayer game, not a production betting platform. The backend owns the arrow position, changing multipliers, bet acceptance, multiplier lock-in, settlement, and payouts. The React client renders server state and sends bet requests; it does not determine results.

**Stack choice:** Sportradar's preferred backend stack is Java/JVM. I used **C# / ASP.NET Core (.NET 10)** because it is my strongest backend stack and allowed me to focus the limited assessment time on the correctness, concurrency, and testability of the game. The architecture uses familiar HTTP APIs, background workers, and real-time messaging concepts that transfer to a JVM implementation. The frontend uses React and TypeScript as requested.

## Current design

```text
React + TypeScript (browser)
    |  REST: place bet / retrieve bet status
    |  SignalR: initial state and live updates
    v
ASP.NET Core API (single instance)
    |-- BetsController (HTTP endpoints)
    |-- GameHub (SignalR connections)
    |-- ArrowMovementService (moves arrow)
    |-- MultiplierUpdateService (updates live multipliers)
    |-- BetCleanupService (removes old settled bets)
    v
GameEngine (singleton, in-memory authoritative state)
    |-- grid, arrow position, movement counter
    |-- current multipliers
    |-- bets, locked multipliers, outcomes and payouts
```

The engine is shared by clients connected to the same server process. Background services update it and publish events. Clients joining mid-game receive the current state and can participate without waiting for a round boundary.

**Game-rule choices:** The grid is 5 × 5. The arrow chooses a random destination block rather than being restricted to adjacent blocks. A bet's stake is allocated across its selected blocks, and each selected block's multiplier is captured when the server accepts the bet. A selection wins when a subsequent arrow movement visits its block; unresolved selections lose after the configurable expiration window (10 movements by default). Settled bets remain retrievable for a configurable period (5 minutes by default) before cleanup.

## Correctness and concurrency

- **Server authority:** The browser never locks a multiplier or calculates an authoritative payout.
- **Consistent state transitions:** Movement, multiplier updates, bet placement, and settlement must coordinate access to the same mutable engine state. The unit/concurrency tests help guard this behavior; they are not a substitute for production load testing.
- **Monetary calculations:** Stake allocation and payouts must use a documented rounding policy and avoid cumulative floating-point errors. A production implementation should specify money units, rounding rules, and reconciliation checks explicitly.
- **Deterministic testing:** A controllable arrow-position generator and configurable expiration window make game outcomes reproducible in tests.
- **Client reconnects:** SignalR delivers live updates while connected. The client can request the current state and previously saved bet IDs after reconnect or refresh, but there is no durable event replay in this slice.

## How this scales

**Current limitation:** A singleton `GameEngine` works only inside one API process. Running multiple independent API replicas would create divergent arrow paths, multipliers, and bet outcomes. A SignalR backplane by itself would not fix that inconsistency.

A scalable design would separate game-state ownership from HTTP/WebSocket connections:

1. **One authoritative game processor per game/shard.** Process ordered movement, multiplier, and bet commands, ensuring all players observe the same logical sequence.
2. **Durable event and bet storage.** Persist accepted bets, locked multipliers, movement identifiers, settlement results, and a replayable audit trail. Use transactional boundaries or an outbox to avoid accepted-but-unrecorded bets.
3. **Stateless API/connection nodes.** Scale REST and SignalR frontends horizontally. Use a suitable real-time fan-out mechanism, such as a managed SignalR service or backplane, to broadcast events from the authoritative processor.
4. **Partitioning and capacity planning.** Partition by game instance or room if the product later supports multiple games; measure movement rate, concurrent connections, bet throughput, broadcast fan-out, and settlement latency before selecting infrastructure.

The main goal is not simply more replicas; it is **one consistent result per accepted bet** under load and failure.

## Failure scenarios and recovery

| Failure | Current slice | Production direction |
| --- | --- | --- |
| API process crashes or restarts | In-memory game state and bets are lost | Durable accepted-bet records, recovery from snapshots/events, reconciliation |
| Client disconnects | Misses live events; may reconnect and query existing bet IDs | State/version resynchronization and replay where needed |
| Multiple API replicas | Independent game states would diverge | Single authoritative processor per game and shared distribution of updates |
| Duplicate bet request or retry | Duplicate submissions may be possible | Idempotency key and deduplication for bet placement |
| Event broadcast fails after settlement | Client may not see an update immediately | Durable settlement, retryable notifications, status polling/reconciliation |
| Database or message broker unavailable | Not applicable to this in-memory slice | Explicit degraded mode, backpressure, recovery procedures, and alerting |

**Security and abuse prevention:** Before handling real money, add authentication, authorization, rate limiting, input and stake limits, fraud controls, secure secrets management, and a complete audit trail. Client-provided bet identifiers must not grant access to other users' bets.

## Technical roadmap

| Priority | Work | Why it matters |
| --- | --- | --- |
| P0 — correctness | Define exact settlement, rounding, retry, and idempotency rules; expand edge-case and concurrency tests | Prevent incorrect or duplicate payouts |
| P0 — durability | Persist accepted bets and settlements; add recovery/reconciliation | Avoid losing liabilities after restarts |
| P1 — operability | Structured logs, metrics, tracing, health checks, alerts, and load tests | Detect and diagnose failures before they affect many players |
| P1 — scale | Introduce authoritative game processor and scalable event fan-out | Support multiple server instances without divergent state |
| P1 — security | Identity, access control, abuse prevention, and secure configuration | Protect users and prevent unauthorized betting actions |
| P2 — experience | Reconnect resynchronization, clearer settlement history, accessibility, and UI polish | Improve reliability and usability for players |

## What I would tell non-technical leadership

The prototype demonstrates the game loop and validates that one server can own the result for many connected viewers. **It is not ready for real-money operation.** The largest risks are lost bets after a restart, inconsistent outcomes if servers are scaled naively, and insufficient auditability of payouts. These are financial and trust risks, not just technical debt.

Before any real-money launch, I would prioritize **settlement correctness, durable records, recovery, and reconciliation** over additional features or visual polish. I would agree on measurable acceptance criteria with product, operations, security, and compliance stakeholders, then expand capacity using observed load rather than assumptions.

## Trade-offs and deliberately excluded work

- In-memory state kept the slice small, easy to run, and focused on gameplay; persistence and recovery are explicitly deferred.
- A single engine makes shared real-time behavior easy to demonstrate, but cannot be replicated independently.
- Random block destinations simplify path generation; a connected geometric path could be introduced as a separate rule without moving settlement logic into the browser.
- The assessment prioritizes working code and tests over a production deployment, identity system, or payment integration.
