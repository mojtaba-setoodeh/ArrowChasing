
import { useEffect, useRef, useState } from 'react'
import * as signalR from '@microsoft/signalr'
import './App.css'

interface Block {
  id: number
  multiplier: number
}

interface BetSelection {
  blockId: number
  stake: number
  lockedMultiplier: number
  status: number
  payout: number
}

interface ConfirmedBet {
  id: string
  totalStake: number
  startMovementNumber: number
  expirationMovementNumber: number
  selections: BetSelection[]
}

const API_URL = 'https://localhost:7194'

const BetStatus = {
  Pending: 0,
  Won: 1,
  Lost: 2
} as const

const BET_STORAGE_KEY = 'arrowChasingBetIds'

function getStoredBetIds(): string[] {
  try {
    const value = sessionStorage.getItem(BET_STORAGE_KEY)
    if (!value) return []

    const parsed: unknown = JSON.parse(value)
    return Array.isArray(parsed)
      ? [...new Set(parsed.filter(
          (id): id is string => typeof id === 'string'
        ))]
      : []
  } catch {
    return []
  }
}

function saveBetId(betId: string): void {
  const ids = getStoredBetIds()
  if (!ids.includes(betId)) {
    sessionStorage.setItem(
      BET_STORAGE_KEY,
      JSON.stringify([betId, ...ids])
    )
  }
}

function removeStoredBetId(betId: string): void {
  sessionStorage.setItem(
    BET_STORAGE_KEY,
    JSON.stringify(getStoredBetIds().filter(id => id !== betId))
  )
}

function App() {
  const [blocks, setBlocks] = useState<Block[]>([])
  const [selectedBlocks, setSelectedBlocks] = useState<number[]>([])
  const [stake, setStake] = useState<number>(10)
  const [confirmedBets, setConfirmedBets] = useState<ConfirmedBet[]>([])
  const [arrowPosition, setArrowPosition] = useState<number>(12)
  const [isConnected, setIsConnected] = useState(false)
  const [isPlacingBet, setIsPlacingBet] = useState(false)
  const [betError, setBetError] = useState<string | null>(null)
  const [isRestoringBets, setIsRestoringBets] = useState(true)

  // Stores the latest multipliers received from SignalR.
  const latestBlocksRef = useRef<Block[]>([])

  // Frozen multiplier snapshot for the current bet.
  const [frozenBlocks, setFrozenBlocks] = useState<Block[] | null>(null)

  // Prevents multiplier updates while a bet is being submitted.
  const freezeRequestedRef = useRef(false)

  const hasActiveBet = confirmedBets.some(bet =>
    bet.selections.some(
      selection => selection.status === BetStatus.Pending
    )
  )

  const isBettingLocked = isPlacingBet || hasActiveBet

  // Show frozen values during betting, live values otherwise.
  const displayedBlocks = frozenBlocks ?? blocks

  const activeBetBlockIds = new Set(
    confirmedBets
      .filter(bet =>
        bet.selections.some(
          selection => selection.status === BetStatus.Pending
        )
      )
      .flatMap(bet =>
        bet.selections.map(selection => selection.blockId)
      )
  )

  const blinkingBlockIds = new Set(
    confirmedBets
      .filter(bet =>
        bet.selections.some(
          selection => selection.status === BetStatus.Pending
        )
      )
      .flatMap(bet =>
        bet.selections
          .filter(
            selection => selection.status === BetStatus.Won
          )
          .map(selection => selection.blockId)
      )
  )

  // SignalR connection.
  useEffect(() => {
    const connection = new signalR.HubConnectionBuilder()
      .withUrl(`${API_URL}/gamehub`)
      .withAutomaticReconnect()
      .build()

    let disposed = false

    connection.on('ArrowMoved', (position: number) => {
      if (!disposed) {
        setArrowPosition(position)
      }
    })

    connection.on(
      'MultipliersUpdated',
      (updatedBlocks: Block[]) => {
        if (disposed) return

        latestBlocksRef.current = updatedBlocks
        setBlocks(updatedBlocks)
      }
    )

    connection.on(
      'InitialGameState',
      (state: {
        arrowPosition: number
        blocks: Block[]
      }) => {
        if (disposed) return

        setArrowPosition(state.arrowPosition)
        latestBlocksRef.current = state.blocks
        setBlocks(state.blocks)
      }
    )

    connection.onreconnecting(() => {
      if (!disposed) setIsConnected(false)
    })

    connection.onreconnected(() => {
      if (!disposed) setIsConnected(true)
    })

    connection.onclose(() => {
      if (!disposed) setIsConnected(false)
    })

    const startConnection = async () => {
      try {
        await connection.start()

        if (disposed) {
          await connection.stop()
          return
        }

        setIsConnected(true)
      } catch (error) {
        if (!disposed) {
          console.error('SignalR connection failed:', error)
          setIsConnected(false)
        }
      }
    }

    void startConnection()

    return () => {
      disposed = true
      void connection.stop()
    }
  }, [])

  // Restore bets saved in this browser tab after a page refresh.
  useEffect(() => {
    let cancelled = false

    const restoreBets = async () => {
      const ids = getStoredBetIds()
      const restored: ConfirmedBet[] = []

      for (const id of ids) {
        if (cancelled) break

        try {
          const response = await fetch(`${API_URL}/api/bets/${id}`)

          if (response.status === 404) {
            removeStoredBetId(id)
            continue
          }

          if (!response.ok) {
            console.error(`Failed to restore bet ${id}: ${response.status}`)
            continue
          }

          restored.push((await response.json()) as ConfirmedBet)
        } catch (error) {
          // Keep the ID so another refresh can retry a temporary failure.
          console.error(`Failed to restore bet ${id}:`, error)
        }
      }

      if (!cancelled) {
        setConfirmedBets(previous => {
          const existingIds = new Set(previous.map(bet => bet.id))
          return [
            ...previous,
            ...restored.filter(bet => !existingIds.has(bet.id))
          ]
        })
        setIsRestoringBets(false)
      }
    }

    void restoreBets()

    return () => {
      cancelled = true
    }
  }, [])

  // Poll pending bets until all selections are settled.
  useEffect(() => {
    const pendingBetIds = confirmedBets
      .filter(bet =>
        bet.selections.some(
          selection => selection.status === BetStatus.Pending
        )
      )
      .map(bet => bet.id)

    if (pendingBetIds.length === 0) return

    let cancelled = false
    let refreshing = false

    const refreshBets = async () => {
      if (refreshing) return
      refreshing = true

      try {
        const results = await Promise.all(
          pendingBetIds.map(async betId => {
            const response = await fetch(`${API_URL}/api/bets/${betId}`)

            if (response.status === 404) {
              return { betId, missing: true as const }
            }

            if (!response.ok) {
              throw new Error(
                `Failed to retrieve bet ${betId}: ${response.status}`
              )
            }

            return {
              betId,
              missing: false as const,
              bet: (await response.json()) as ConfirmedBet
            }
          })
        )

        if (cancelled) return

        const missingIds = new Set(
          results.filter(result => result.missing).map(result => result.betId)
        )

        missingIds.forEach(removeStoredBetId)

        const updatedBets = new Map(
          results
            .filter(result => !result.missing)
            .map(result => [result.betId, result.bet])
        )

        setConfirmedBets(previous =>
          previous
            .filter(bet => !missingIds.has(bet.id))
            .map(bet => updatedBets.get(bet.id) ?? bet)
        )
      } catch (error) {
        if (!cancelled) {
          console.error('Failed to refresh bets:', error)
        }
      } finally {
        refreshing = false
      }
    }

    const intervalId = window.setInterval(() => {
      void refreshBets()
    }, 1000)

    return () => {
      cancelled = true
      window.clearInterval(intervalId)
    }
  }, [confirmedBets])

  // After refresh, freeze the full grid using current live values for
  // unselected blocks and server-confirmed odds for selected blocks.
  useEffect(() => {
    if (isRestoringBets || frozenBlocks !== null || blocks.length === 0) {
      return
    }

    const activeBet = confirmedBets.find(bet =>
      bet.selections.some(selection => selection.status === BetStatus.Pending)
    )

    if (!activeBet) return

    const lockedOdds = new Map(
      activeBet.selections.map(selection => [
        selection.blockId,
        selection.lockedMultiplier
      ])
    )

    setFrozenBlocks(blocks.map(block => ({
      ...block,
      multiplier: lockedOdds.get(block.id) ?? block.multiplier
    })))
  }, [blocks, confirmedBets, frozenBlocks, isRestoringBets])

  // Resume live multiplier updates only after restoration and settlement.
  useEffect(() => {
    if (!isRestoringBets && !hasActiveBet && !isPlacingBet && frozenBlocks !== null) {
      setFrozenBlocks(null)
      freezeRequestedRef.current = false
    }
  }, [hasActiveBet, isPlacingBet, isRestoringBets, frozenBlocks])

  const toggleBlock = (blockId: number) => {
    setSelectedBlocks(previous =>
      previous.includes(blockId)
        ? previous.filter(id => id !== blockId)
        : [...previous, blockId]
    )
  }

  const placeBet = async () => {
    if (
      !isConnected ||
      isBettingLocked ||
      isRestoringBets ||
      !Number.isFinite(stake) ||
      stake <= 0 ||
      selectedBlocks.length === 0
    ) {
      return
    }

    setIsPlacingBet(true)
    setBetError(null)

    // Freeze all displayed multipliers immediately on click.
    freezeRequestedRef.current = true
    setFrozenBlocks([...latestBlocksRef.current])

    try {
      const response = await fetch(
        `${API_URL}/api/bets`,
        {
          method: 'POST',
          headers: {
            'Content-Type': 'application/json'
          },
          body: JSON.stringify({
            totalStake: stake,
            blockIds: selectedBlocks
          })
        }
      )

      if (!response.ok) {
        const errorBody = await response
          .json()
          .catch(() => null)

        throw new Error(
          errorBody?.error ??
          `Bet placement failed (${response.status})`
        )
      }

      const confirmedBet =
        (await response.json()) as ConfirmedBet

      saveBetId(confirmedBet.id)

      // Correct selected values to the actual multipliers locked by the API.
      const lockedOdds = new Map(
        confirmedBet.selections.map(selection => [
          selection.blockId,
          selection.lockedMultiplier
        ])
      )
      setFrozenBlocks(previous => previous?.map(block => ({
        ...block,
        multiplier: lockedOdds.get(block.id) ?? block.multiplier
      })) ?? null)

      setConfirmedBets(previous => [
        confirmedBet,
        ...previous
      ])

      setSelectedBlocks([])
    } catch (error) {
      console.error('Bet placement failed:', error)

      // Resume multiplier updates if the request fails.
      setFrozenBlocks(null)
      freezeRequestedRef.current = false

      setBetError(
        error instanceof Error
          ? error.message
          : 'Unexpected error while placing bet'
      )
    } finally {
      setIsPlacingBet(false)
    }
  }

  return (
    <main className="game">
      <h1>Arrow Chasing Game</h1>

      <p>
        Select one or more blocks, enter your total stake,
        and place your bet.
      </p>

      <p>
        Server connection:{' '}
        <strong>
          {isConnected ? 'Connected' : 'Disconnected'}
        </strong>
      </p>

      <div className="grid">
        {displayedBlocks.map(block => {
          const isSelected =
            selectedBlocks.includes(block.id) ||
            activeBetBlockIds.has(block.id)

          const isBlinking =
            blinkingBlockIds.has(block.id)

          return (
            <button
              key={block.id}
              type="button"
              className={`block ${
                isSelected ? 'selected' : ''
              } ${
                isBlinking ? 'blink' : ''
              }`}
              onClick={() => toggleBlock(block.id)}
            >
              <span>
                {block.multiplier.toFixed(2)}x
              </span>

              {arrowPosition === block.id && (
                <span className="arrow">➤</span>
              )}
            </button>
          )
        })}
      </div>

      <p>
        Selected blocks: {selectedBlocks.length}
      </p>

      <div className="bet-controls">
        <label htmlFor="stake">
          Total Stake Amount (€)
        </label>

        <input
          id="stake"
          type="number"
          min="0.01"
          step="0.01"
          value={stake}
          onChange={event =>
            setStake(Number(event.target.value))
          }
        />

        <p>
          Approximate stake per block:{' '}
          {selectedBlocks.length > 0
            ? `€${(
                stake / selectedBlocks.length
              ).toFixed(2)}`
            : 'Select blocks first'}
        </p>

        <button
          type="button"
          onClick={() => void placeBet()}
          disabled={
            isBettingLocked ||
            isRestoringBets ||
            !isConnected ||
            selectedBlocks.length === 0 ||
            !Number.isFinite(stake) ||
            stake <= 0
          }
        >
          {isRestoringBets
            ? 'Restoring Bets...'
            : isPlacingBet
              ? 'Placing Bet...'
            : hasActiveBet
              ? 'Waiting for Results...'
              : 'Place Bet'}
        </button>

        {betError && (
          <p role="alert" className="bet-error">
            {betError}
          </p>
        )}
      </div>

      {confirmedBets.length > 0 && (
        <section className="bet-results">
          <h2>Confirmed Bets</h2>

          {confirmedBets.map(bet => {
            const isSettled = bet.selections.every(
              selection =>
                selection.status !== BetStatus.Pending
            )

            const totalPayout =
              bet.selections.reduce(
                (total, selection) =>
                  total + selection.payout,
                0
              )

            const netResult =
              totalPayout - bet.totalStake

            return (
              <div
                key={bet.id}
                className="confirmed-bet"
              >
                <h3>
                  Bet #{bet.id.slice(0, 8)}
                </h3>

                <p>
                  Total Stake: €
                  {bet.totalStake.toFixed(2)}
                </p>

                <p>
                  Eligible movements:{' '}
                  {bet.startMovementNumber + 1}
                  {' to '}
                  {bet.expirationMovementNumber}
                </p>

                <p>
                  Bet Status:{' '}
                  <strong>
                    {isSettled
                      ? 'Settled'
                      : 'In Progress'}
                  </strong>
                </p>

                <ul>
                  {bet.selections.map(selection => (
                    <li key={selection.blockId}>
                      Block {selection.blockId + 1}
                      {' — '}
                      €{selection.stake.toFixed(2)}
                      {' @ '}
                      {selection.lockedMultiplier.toFixed(2)}x
                      {' — '}
                      <strong>
                        {selection.status ===
                        BetStatus.Pending
                          ? 'Pending'
                          : selection.status ===
                              BetStatus.Won
                            ? 'Won'
                            : 'Lost'}
                      </strong>

                      {selection.status ===
                        BetStatus.Won && (
                        <span>
                          {' — '}Payout: €
                          {selection.payout.toFixed(2)}
                        </span>
                      )}
                    </li>
                  ))}
                </ul>

                {isSettled && (
                  <div className="bet-summary">
                    <p>
                      Total Payout: €
                      {totalPayout.toFixed(2)}
                    </p>

                    <p>
                      Net Result:{' '}
                      <strong>
                        {netResult >= 0 ? '+' : '-'}
                        €
                        {Math.abs(netResult).toFixed(2)}
                      </strong>
                    </p>
                  </div>
                )}
              </div>
            )
          })}
        </section>
      )}
    </main>
  )
}

export default App