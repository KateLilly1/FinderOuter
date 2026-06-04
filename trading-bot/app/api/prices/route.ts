import { NextRequest, NextResponse } from "next/server";

const CRYPTO_IDS: Record<string, string> = {
  BTC: "bitcoin",
  ETH: "ethereum",
  SOL: "solana",
  BNB: "binancecoin",
  ADA: "cardano",
  DOGE: "dogecoin",
  AVAX: "avalanche-2",
  MATIC: "matic-network",
};

// Simulated stock prices with realistic variance
const BASE_STOCK_PRICES: Record<string, number> = {
  AAPL: 213.49,
  MSFT: 451.23,
  GOOGL: 178.85,
  AMZN: 225.0,
  NVDA: 137.71,
  TSLA: 248.5,
  META: 622.15,
  JPM: 256.4,
};

function addVariance(price: number): number {
  const variance = (Math.random() - 0.5) * 0.02; // ±1%
  return parseFloat((price * (1 + variance)).toFixed(2));
}

export async function GET(request: NextRequest) {
  const { searchParams } = new URL(request.url);
  const type = searchParams.get("type") || "all";

  try {
    let cryptoPrices: Record<string, { price: number; change24h: number }> = {};
    let stockPrices: Record<string, { price: number; change24h: number }> = {};

    if (type === "all" || type === "crypto") {
      const ids = Object.values(CRYPTO_IDS).join(",");
      const res = await fetch(
        `https://api.coingecko.com/api/v3/simple/price?ids=${ids}&vs_currencies=usd&include_24hr_change=true`,
        { next: { revalidate: 60 } }
      );

      if (res.ok) {
        const data = await res.json();
        for (const [symbol, id] of Object.entries(CRYPTO_IDS)) {
          const coin = data[id];
          if (coin) {
            cryptoPrices[symbol] = {
              price: coin.usd,
              change24h: coin.usd_24h_change ?? 0,
            };
          }
        }
      }
    }

    if (type === "all" || type === "stocks") {
      for (const [symbol, base] of Object.entries(BASE_STOCK_PRICES)) {
        const price = addVariance(base);
        const change = parseFloat(((Math.random() - 0.4) * 4).toFixed(2));
        stockPrices[symbol] = { price, change24h: change };
      }
    }

    return NextResponse.json({ crypto: cryptoPrices, stocks: stockPrices });
  } catch {
    return NextResponse.json({ crypto: {}, stocks: {} }, { status: 500 });
  }
}
