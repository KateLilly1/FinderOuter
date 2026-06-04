import { NextRequest, NextResponse } from "next/server";
import Anthropic from "@anthropic-ai/sdk";

const client = new Anthropic();

export async function POST(request: NextRequest) {
  try {
    const body = await request.json();
    const { symbol, type, currentPrice, change24h, portfolio, cash } = body;

    const positionInfo = portfolio[symbol]
      ? `Currently holding ${portfolio[symbol].shares} shares at avg cost $${portfolio[symbol].avgCost.toFixed(2)}`
      : "No current position";

    const prompt = `You are an AI trading analyst for a paper trading (simulation) platform.

Asset: ${symbol} (${type})
Current Price: $${currentPrice}
24h Change: ${change24h > 0 ? "+" : ""}${change24h?.toFixed(2)}%
${positionInfo}
Available Cash: $${cash.toFixed(2)}

Analyze this asset and provide a trading recommendation. Consider:
- Current price momentum (24h change)
- Risk management (don't recommend more than 10% of portfolio in one position)
- Whether to BUY, SELL, or HOLD
- A specific quantity to trade

Respond in this exact JSON format:
{
  "action": "BUY" | "SELL" | "HOLD",
  "quantity": <number of shares/coins, 0 if HOLD>,
  "confidence": <1-10>,
  "reasoning": "<2-3 sentence explanation>",
  "riskLevel": "LOW" | "MEDIUM" | "HIGH"
}`;

    const message = await client.messages.create({
      model: "claude-sonnet-4-6",
      max_tokens: 512,
      messages: [{ role: "user", content: prompt }],
    });

    const content = message.content[0];
    if (content.type !== "text") {
      throw new Error("Unexpected response type");
    }

    const jsonMatch = content.text.match(/\{[\s\S]*\}/);
    if (!jsonMatch) {
      throw new Error("No JSON found in response");
    }

    const recommendation = JSON.parse(jsonMatch[0]);
    return NextResponse.json({ recommendation, symbol, currentPrice });
  } catch (error) {
    console.error("Analysis error:", error);
    return NextResponse.json(
      { error: "Analysis failed. Check your ANTHROPIC_API_KEY." },
      { status: 500 }
    );
  }
}
