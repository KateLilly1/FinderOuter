import { NextRequest, NextResponse } from "next/server";
import { executeTrade, getStore } from "@/lib/store";

export async function POST(request: NextRequest) {
  try {
    const body = await request.json();
    const { symbol, type, action, shares, price, aiReasoning } = body;

    if (!symbol || !type || !action || !shares || !price) {
      return NextResponse.json({ error: "Missing required fields" }, { status: 400 });
    }

    if (shares <= 0) {
      return NextResponse.json({ error: "Shares must be positive" }, { status: 400 });
    }

    const result = executeTrade({ symbol, type, action, shares, price, total: shares * price, aiReasoning });

    if (!result.success) {
      return NextResponse.json({ error: result.error }, { status: 400 });
    }

    return NextResponse.json({ success: true, portfolio: getStore() });
  } catch (error) {
    console.error("Trade error:", error);
    return NextResponse.json({ error: "Trade execution failed" }, { status: 500 });
  }
}

export async function GET() {
  return NextResponse.json(getStore());
}
