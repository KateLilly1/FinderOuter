"use client";

import { useState, useEffect, useCallback } from "react";
import {
  TrendingUp,
  TrendingDown,
  Bot,
  RefreshCw,
  DollarSign,
  BarChart3,
  Clock,
  Zap,
  AlertTriangle,
} from "lucide-react";

interface PriceData {
  price: number;
  change24h: number;
}

interface Prices {
  crypto: Record<string, PriceData>;
  stocks: Record<string, PriceData>;
}

interface Position {
  symbol: string;
  type: "stock" | "crypto";
  shares: number;
  avgCost: number;
  currentPrice: number;
}

interface Trade {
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

interface Recommendation {
  action: "BUY" | "SELL" | "HOLD";
  quantity: number;
  confidence: number;
  reasoning: string;
  riskLevel: "LOW" | "MEDIUM" | "HIGH";
}

const CRYPTO_SYMBOLS = ["BTC", "ETH", "SOL", "BNB", "ADA", "DOGE"];
const STOCK_SYMBOLS = ["AAPL", "MSFT", "GOOGL", "NVDA", "TSLA", "META"];

export default function TradingBot() {
  const [prices, setPrices] = useState<Prices>({ crypto: {}, stocks: {} });
  const [cash, setCash] = useState(100000);
  const [positions, setPositions] = useState<Record<string, Position>>({});
  const [trades, setTrades] = useState<Trade[]>([]);
  const [selectedSymbol, setSelectedSymbol] = useState("BTC");
  const [selectedType, setSelectedType] = useState<"stock" | "crypto">("crypto");
  const [recommendation, setRecommendation] = useState<Recommendation | null>(null);
  const [analyzing, setAnalyzing] = useState(false);
  const [trading, setTrading] = useState(false);
  const [loadingPrices, setLoadingPrices] = useState(true);
  const [lastUpdate, setLastUpdate] = useState<Date | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [manualShares, setManualShares] = useState<number | "">("");
  const [manualAction, setManualAction] = useState<"BUY" | "SELL">("BUY");

  const fetchPrices = useCallback(async () => {
    setLoadingPrices(true);
    try {
      const res = await fetch("/api/prices");
      if (res.ok) {
        const data = await res.json();
        setPrices(data);
        setLastUpdate(new Date());
      }
    } finally {
      setLoadingPrices(false);
    }
  }, []);

  const fetchPortfolio = useCallback(async () => {
    const res = await fetch("/api/trade");
    if (res.ok) {
      const data = await res.json();
      setCash(data.cash);
      setPositions(data.positions);
      setTrades(data.trades);
    }
  }, []);

  useEffect(() => {
    fetchPrices();
    fetchPortfolio();
    const interval = setInterval(fetchPrices, 60000);
    return () => clearInterval(interval);
  }, [fetchPrices, fetchPortfolio]);

  const currentPrice =
    selectedType === "crypto"
      ? prices.crypto[selectedSymbol]?.price
      : prices.stocks[selectedSymbol]?.price;

  const currentChange =
    selectedType === "crypto"
      ? prices.crypto[selectedSymbol]?.change24h
      : prices.stocks[selectedSymbol]?.change24h;

  async function analyzeWithAI() {
    if (!currentPrice) return;
    setAnalyzing(true);
    setError(null);
    setRecommendation(null);
    try {
      const res = await fetch("/api/analyze", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          symbol: selectedSymbol,
          type: selectedType,
          currentPrice,
          change24h: currentChange,
          portfolio: positions,
          cash,
        }),
      });
      const data = await res.json();
      if (!res.ok) {
        setError(data.error || "Analysis failed");
      } else {
        setRecommendation(data.recommendation);
      }
    } catch {
      setError("Network error during analysis");
    } finally {
      setAnalyzing(false);
    }
  }

  async function executeTrade(
    action: "BUY" | "SELL",
    shares: number,
    reasoning: string
  ) {
    if (!currentPrice || shares <= 0) return;
    setTrading(true);
    setError(null);
    try {
      const res = await fetch("/api/trade", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          symbol: selectedSymbol,
          type: selectedType,
          action,
          shares,
          price: currentPrice,
          aiReasoning: reasoning,
        }),
      });
      const data = await res.json();
      if (!res.ok) {
        setError(data.error || "Trade failed");
      } else {
        setCash(data.portfolio.cash);
        setPositions(data.portfolio.positions);
        setTrades(data.portfolio.trades);
        setRecommendation(null);
        setManualShares("");
      }
    } catch {
      setError("Network error during trade");
    } finally {
      setTrading(false);
    }
  }

  function portfolioValue() {
    return Object.values(positions).reduce((sum, pos) => {
      const p =
        pos.type === "crypto"
          ? prices.crypto[pos.symbol]?.price
          : prices.stocks[pos.symbol]?.price;
      return sum + pos.shares * (p ?? pos.currentPrice);
    }, 0);
  }

  const totalValue = cash + portfolioValue();

  const riskColors = {
    LOW: "text-green-400",
    MEDIUM: "text-yellow-400",
    HIGH: "text-red-400",
  };

  const actionColors = {
    BUY: "text-green-400",
    SELL: "text-red-400",
    HOLD: "text-yellow-400",
  };

  return (
    <div className="min-h-screen bg-gray-950 p-4 md:p-6">
      {/* Header */}
      <div className="mb-6 flex items-center justify-between">
        <div className="flex items-center gap-3">
          <Bot className="h-8 w-8 text-blue-400" />
          <div>
            <h1 className="text-xl font-bold text-white">AI Trading Bot</h1>
            <p className="text-xs text-gray-500">Paper trading simulation — no real money</p>
          </div>
        </div>
        <div className="flex items-center gap-2 text-xs text-gray-500">
          <Clock className="h-3 w-3" />
          {lastUpdate ? lastUpdate.toLocaleTimeString() : "Loading..."}
          <button
            onClick={fetchPrices}
            disabled={loadingPrices}
            className="ml-2 rounded p-1 hover:bg-gray-800"
          >
            <RefreshCw className={`h-3 w-3 ${loadingPrices ? "animate-spin" : ""}`} />
          </button>
        </div>
      </div>

      {/* Portfolio Summary */}
      <div className="mb-6 grid grid-cols-2 gap-3 md:grid-cols-4">
        <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
          <p className="mb-1 text-xs text-gray-500">Total Value</p>
          <p className="text-lg font-bold text-white">${totalValue.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</p>
          <p className={`text-xs ${totalValue >= 100000 ? "text-green-400" : "text-red-400"}`}>
            {totalValue >= 100000 ? "+" : ""}${(totalValue - 100000).toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })} from start
          </p>
        </div>
        <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
          <p className="mb-1 text-xs text-gray-500">Cash</p>
          <p className="text-lg font-bold text-white">${cash.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</p>
          <p className="text-xs text-gray-500">{((cash / totalValue) * 100).toFixed(1)}% of portfolio</p>
        </div>
        <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
          <p className="mb-1 text-xs text-gray-500">Invested</p>
          <p className="text-lg font-bold text-white">${portfolioValue().toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</p>
          <p className="text-xs text-gray-500">{Object.keys(positions).length} positions</p>
        </div>
        <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
          <p className="mb-1 text-xs text-gray-500">Trades</p>
          <p className="text-lg font-bold text-white">{trades.length}</p>
          <p className="text-xs text-gray-500">total executed</p>
        </div>
      </div>

      <div className="grid gap-6 lg:grid-cols-3">
        {/* Left Panel: Asset Selection + AI Analysis */}
        <div className="lg:col-span-1 space-y-4">
          {/* Type Toggle */}
          <div className="flex gap-2">
            <button
              onClick={() => { setSelectedType("crypto"); setSelectedSymbol("BTC"); setRecommendation(null); }}
              className={`flex-1 rounded-lg py-2 text-sm font-medium transition-colors ${selectedType === "crypto" ? "bg-blue-600 text-white" : "bg-gray-800 text-gray-400 hover:bg-gray-700"}`}
            >
              Crypto
            </button>
            <button
              onClick={() => { setSelectedType("stock"); setSelectedSymbol("AAPL"); setRecommendation(null); }}
              className={`flex-1 rounded-lg py-2 text-sm font-medium transition-colors ${selectedType === "stock" ? "bg-blue-600 text-white" : "bg-gray-800 text-gray-400 hover:bg-gray-700"}`}
            >
              Stocks
            </button>
          </div>

          {/* Symbol Grid */}
          <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
            <p className="mb-3 text-xs font-medium uppercase tracking-wider text-gray-500">
              {selectedType === "crypto" ? "Cryptocurrencies" : "Stocks"}
            </p>
            <div className="grid grid-cols-2 gap-2">
              {(selectedType === "crypto" ? CRYPTO_SYMBOLS : STOCK_SYMBOLS).map((sym) => {
                const data = selectedType === "crypto" ? prices.crypto[sym] : prices.stocks[sym];
                const isSelected = selectedSymbol === sym;
                return (
                  <button
                    key={sym}
                    onClick={() => { setSelectedSymbol(sym); setRecommendation(null); }}
                    className={`rounded-lg p-2 text-left transition-colors ${isSelected ? "border border-blue-500 bg-blue-900/30" : "border border-gray-700 bg-gray-800 hover:bg-gray-750"}`}
                  >
                    <p className="text-sm font-bold text-white">{sym}</p>
                    {data ? (
                      <>
                        <p className="text-xs text-gray-300">${data.price < 1 ? data.price.toFixed(4) : data.price.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}</p>
                        <p className={`text-xs ${data.change24h >= 0 ? "text-green-400" : "text-red-400"}`}>
                          {data.change24h >= 0 ? "▲" : "▼"} {Math.abs(data.change24h).toFixed(2)}%
                        </p>
                      </>
                    ) : (
                      <p className="text-xs text-gray-600">Loading...</p>
                    )}
                  </button>
                );
              })}
            </div>
          </div>

          {/* AI Analysis */}
          <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
            <div className="mb-3 flex items-center gap-2">
              <Zap className="h-4 w-4 text-yellow-400" />
              <p className="text-sm font-medium text-white">AI Analysis</p>
            </div>
            {currentPrice && (
              <div className="mb-3 rounded-lg bg-gray-800 p-3">
                <p className="text-xs text-gray-500">{selectedSymbol} Current Price</p>
                <p className="text-xl font-bold text-white">
                  ${currentPrice < 1 ? currentPrice.toFixed(4) : currentPrice.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                </p>
                {currentChange !== undefined && (
                  <p className={`flex items-center gap-1 text-sm ${currentChange >= 0 ? "text-green-400" : "text-red-400"}`}>
                    {currentChange >= 0 ? <TrendingUp className="h-3 w-3" /> : <TrendingDown className="h-3 w-3" />}
                    {currentChange >= 0 ? "+" : ""}{currentChange.toFixed(2)}% (24h)
                  </p>
                )}
              </div>
            )}

            <button
              onClick={analyzeWithAI}
              disabled={analyzing || !currentPrice}
              className="mb-3 w-full rounded-lg bg-blue-600 py-2 text-sm font-medium text-white transition-colors hover:bg-blue-500 disabled:cursor-not-allowed disabled:opacity-50"
            >
              {analyzing ? "Analyzing with Claude AI..." : "Analyze with AI"}
            </button>

            {error && (
              <div className="mb-3 flex items-start gap-2 rounded-lg bg-red-900/30 border border-red-800 p-3">
                <AlertTriangle className="h-4 w-4 text-red-400 flex-shrink-0 mt-0.5" />
                <p className="text-xs text-red-400">{error}</p>
              </div>
            )}

            {recommendation && (
              <div className="rounded-lg border border-gray-700 bg-gray-800 p-3 space-y-2">
                <div className="flex items-center justify-between">
                  <span className={`text-lg font-bold ${actionColors[recommendation.action]}`}>
                    {recommendation.action}
                  </span>
                  <div className="text-right">
                    <span className={`text-xs font-medium ${riskColors[recommendation.riskLevel]}`}>
                      {recommendation.riskLevel} RISK
                    </span>
                    <p className="text-xs text-gray-500">Confidence: {recommendation.confidence}/10</p>
                  </div>
                </div>
                {recommendation.quantity > 0 && (
                  <p className="text-xs text-gray-400">
                    Suggested: {recommendation.quantity} {selectedType === "crypto" ? "coins" : "shares"}
                    {currentPrice && (
                      <span className="text-gray-500">
                        {" "}(≈${(recommendation.quantity * currentPrice).toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })})
                      </span>
                    )}
                  </p>
                )}
                <p className="text-xs text-gray-400 leading-relaxed">{recommendation.reasoning}</p>
                {recommendation.action !== "HOLD" && recommendation.quantity > 0 && currentPrice && (
                  <button
                    onClick={() => executeTrade(recommendation.action as "BUY" | "SELL", recommendation.quantity, recommendation.reasoning)}
                    disabled={trading}
                    className={`w-full rounded-lg py-2 text-sm font-medium text-white transition-colors disabled:opacity-50 ${recommendation.action === "BUY" ? "bg-green-600 hover:bg-green-500" : "bg-red-600 hover:bg-red-500"}`}
                  >
                    {trading ? "Executing..." : `Execute AI ${recommendation.action}`}
                  </button>
                )}
              </div>
            )}
          </div>

          {/* Manual Trade */}
          <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
            <p className="mb-3 text-sm font-medium text-white">Manual Trade</p>
            <div className="space-y-2">
              <div className="flex gap-2">
                <button
                  onClick={() => setManualAction("BUY")}
                  className={`flex-1 rounded py-1.5 text-sm ${manualAction === "BUY" ? "bg-green-600 text-white" : "bg-gray-800 text-gray-400"}`}
                >
                  BUY
                </button>
                <button
                  onClick={() => setManualAction("SELL")}
                  className={`flex-1 rounded py-1.5 text-sm ${manualAction === "SELL" ? "bg-red-600 text-white" : "bg-gray-800 text-gray-400"}`}
                >
                  SELL
                </button>
              </div>
              <input
                type="number"
                value={manualShares}
                onChange={(e) => setManualShares(e.target.value === "" ? "" : parseFloat(e.target.value))}
                placeholder="Quantity"
                min="0"
                step={selectedType === "crypto" ? "0.001" : "1"}
                className="w-full rounded-lg border border-gray-700 bg-gray-800 px-3 py-2 text-sm text-white placeholder-gray-600 focus:border-blue-500 focus:outline-none"
              />
              {manualShares !== "" && currentPrice && (
                <p className="text-xs text-gray-500">
                  Total: ${(Number(manualShares) * currentPrice).toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                </p>
              )}
              <button
                onClick={() => executeTrade(manualAction, Number(manualShares), "Manual trade")}
                disabled={trading || !manualShares || Number(manualShares) <= 0 || !currentPrice}
                className="w-full rounded-lg bg-gray-700 py-2 text-sm font-medium text-white transition-colors hover:bg-gray-600 disabled:cursor-not-allowed disabled:opacity-50"
              >
                {trading ? "Executing..." : `${manualAction} ${selectedSymbol}`}
              </button>
            </div>
          </div>
        </div>

        {/* Right Panel: Positions + Trade History */}
        <div className="lg:col-span-2 space-y-4">
          {/* Positions */}
          <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
            <div className="mb-3 flex items-center gap-2">
              <BarChart3 className="h-4 w-4 text-blue-400" />
              <p className="text-sm font-medium text-white">Open Positions</p>
            </div>
            {Object.keys(positions).length === 0 ? (
              <p className="py-6 text-center text-sm text-gray-600">No open positions. Use AI analysis or manual trade to start.</p>
            ) : (
              <div className="space-y-2">
                {Object.values(positions).map((pos) => {
                  const livePrice =
                    pos.type === "crypto"
                      ? prices.crypto[pos.symbol]?.price
                      : prices.stocks[pos.symbol]?.price;
                  const price = livePrice ?? pos.currentPrice;
                  const value = pos.shares * price;
                  const cost = pos.shares * pos.avgCost;
                  const pnl = value - cost;
                  const pnlPct = (pnl / cost) * 100;
                  return (
                    <div key={pos.symbol} className="flex items-center justify-between rounded-lg border border-gray-700 bg-gray-800 p-3">
                      <div>
                        <div className="flex items-center gap-2">
                          <span className="font-bold text-white">{pos.symbol}</span>
                          <span className={`rounded px-1.5 py-0.5 text-xs ${pos.type === "crypto" ? "bg-orange-900/50 text-orange-400" : "bg-blue-900/50 text-blue-400"}`}>
                            {pos.type}
                          </span>
                        </div>
                        <p className="text-xs text-gray-500">
                          {pos.shares} @ ${pos.avgCost.toFixed(2)} avg
                        </p>
                      </div>
                      <div className="text-right">
                        <p className="font-medium text-white">
                          ${value.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                        </p>
                        <p className={`text-xs ${pnl >= 0 ? "text-green-400" : "text-red-400"}`}>
                          {pnl >= 0 ? "+" : ""}${pnl.toFixed(2)} ({pnlPct >= 0 ? "+" : ""}{pnlPct.toFixed(2)}%)
                        </p>
                      </div>
                    </div>
                  );
                })}
              </div>
            )}
          </div>

          {/* Trade History */}
          <div className="rounded-xl border border-gray-800 bg-gray-900 p-4">
            <div className="mb-3 flex items-center gap-2">
              <DollarSign className="h-4 w-4 text-green-400" />
              <p className="text-sm font-medium text-white">Trade History</p>
            </div>
            {trades.length === 0 ? (
              <p className="py-6 text-center text-sm text-gray-600">No trades yet.</p>
            ) : (
              <div className="max-h-80 space-y-2 overflow-y-auto pr-1">
                {trades.map((trade) => (
                  <div key={trade.id} className="rounded-lg border border-gray-700 bg-gray-800 p-3">
                    <div className="flex items-center justify-between mb-1">
                      <div className="flex items-center gap-2">
                        <span className={`rounded px-1.5 py-0.5 text-xs font-bold ${trade.action === "BUY" ? "bg-green-900/50 text-green-400" : "bg-red-900/50 text-red-400"}`}>
                          {trade.action}
                        </span>
                        <span className="text-sm font-medium text-white">{trade.symbol}</span>
                        <span className="text-xs text-gray-500">{trade.shares} @ ${trade.price.toFixed(2)}</span>
                      </div>
                      <span className="text-sm font-medium text-white">
                        ${trade.total.toLocaleString("en-US", { minimumFractionDigits: 2, maximumFractionDigits: 2 })}
                      </span>
                    </div>
                    {trade.aiReasoning && trade.aiReasoning !== "Manual trade" && (
                      <p className="text-xs text-gray-500 leading-relaxed">
                        <span className="text-blue-400">AI:</span> {trade.aiReasoning}
                      </p>
                    )}
                    <p className="mt-1 text-xs text-gray-600">
                      {new Date(trade.timestamp).toLocaleString()}
                    </p>
                  </div>
                ))}
              </div>
            )}
          </div>

          {/* Disclaimer */}
          <div className="rounded-xl border border-yellow-900/50 bg-yellow-900/10 p-4">
            <div className="flex items-start gap-2">
              <AlertTriangle className="h-4 w-4 text-yellow-500 flex-shrink-0 mt-0.5" />
              <p className="text-xs text-yellow-600 leading-relaxed">
                <span className="font-medium text-yellow-500">Paper Trading Only.</span> This is a simulation using virtual money ($100,000 starting balance). No real trades are executed. AI analysis is for educational purposes and does not constitute financial advice. Always do your own research before investing real money.
              </p>
            </div>
          </div>
        </div>
      </div>
    </div>
  );
}
