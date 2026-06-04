// In-memory store for paper trading state (resets on server restart)
export interface Position {
  symbol: string;
  type: "stock" | "crypto";
  shares: number;
  avgCost: number;
  currentPrice: number;
}

export interface Trade {
  id: string;
  timestamp: string;
  symbol: string;
  type: "stock" | "crypto";
  action: "BUY" | "SELL";
  shares: number;
  price: number;
  total: number;
  aiReasoning: string;
}

export interface PortfolioStore {
  cash: number;
  positions: Record<string, Position>;
  trades: Trade[];
}

const store: PortfolioStore = {
  cash: 100000, // Start with $100k paper money
  positions: {},
  trades: [],
};

export function getStore(): PortfolioStore {
  return store;
}

export function executeTrade(trade: Omit<Trade, "id" | "timestamp">): { success: boolean; error?: string } {
  const cost = trade.shares * trade.price;

  if (trade.action === "BUY") {
    if (store.cash < cost) {
      return { success: false, error: "Insufficient cash balance" };
    }
    store.cash -= cost;
    const existing = store.positions[trade.symbol];
    if (existing) {
      const totalShares = existing.shares + trade.shares;
      existing.avgCost = (existing.shares * existing.avgCost + cost) / totalShares;
      existing.shares = totalShares;
      existing.currentPrice = trade.price;
    } else {
      store.positions[trade.symbol] = {
        symbol: trade.symbol,
        type: trade.type,
        shares: trade.shares,
        avgCost: trade.price,
        currentPrice: trade.price,
      };
    }
  } else {
    const pos = store.positions[trade.symbol];
    if (!pos || pos.shares < trade.shares) {
      return { success: false, error: "Insufficient shares to sell" };
    }
    store.cash += cost;
    pos.shares -= trade.shares;
    pos.currentPrice = trade.price;
    if (pos.shares === 0) {
      delete store.positions[trade.symbol];
    }
  }

  store.trades.unshift({
    ...trade,
    id: Math.random().toString(36).slice(2),
    timestamp: new Date().toISOString(),
  });

  return { success: true };
}
