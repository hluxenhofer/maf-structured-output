"use client";

import { useState } from "react";
import { useAgent } from "@copilotkit/react-core/v2";
import { auditViewSchema } from "@/lib/audit";
import { formatEur } from "@/lib/format";
import { GapBar } from "./GapBar";
import { SourcePane } from "./SourcePane";
import { StatusBadge } from "./StatusBadge";

function Tile({ label, value, hint }: { label: string; value: string; hint?: string }) {
  return (
    <div className="rounded-lg px-4 py-3" style={{ border: "1px solid var(--viz-border)" }}>
      <div className="text-xs uppercase tracking-wide" style={{ color: "var(--viz-ink-2)" }}>{label}</div>
      <div className="mt-1 text-2xl font-semibold tabular-nums">{value}</div>
      {hint && <div className="text-xs" style={{ color: "var(--viz-ink-2)" }}>{hint}</div>}
    </div>
  );
}

export function AuditBoard() {
  const { agent } = useAgent();
  // The user's pick applies to the snapshot it was made on; a new snapshot selects the first problem again.
  const [pick, setPick] = useState<{ state: unknown; index: number }>();

  const parsed = auditViewSchema.safeParse(agent.state);
  if (!parsed.success) {
    return (
      <p className="viz-root mx-6 rounded-xl p-8 text-sm" role="status" style={{ border: "1px solid var(--viz-border)", color: "var(--viz-ink-2)" }}>
        {agent.isRunning ? "Reading the inbox…" : "Ask the assistant to audit a period, for example “Audit Q3 2026”."}
      </p>
    );
  }

  const view = parsed.data;
  const busy = agent.isRunning;
  const firstProblem = view.deals.findIndex((d) => d.status !== "match" && d.status !== "unsigned");
  const selected = pick && pick.state === agent.state ? pick.index : Math.max(firstProblem, 0);
  const deal = view.deals[selected];

  return (
    <section className="viz-root mx-6 rounded-xl p-5" style={{ border: "1px solid var(--viz-border)" }} aria-busy={busy}>
      <header className="flex flex-wrap items-baseline justify-between gap-2">
        <h2 className="text-base font-semibold">Sales audit</h2>
        <span className="text-sm" style={{ color: "var(--viz-ink-2)" }}>{view.period.from} to {view.period.to}</span>
      </header>

      <div className="mt-3 grid grid-cols-2 gap-3 md:grid-cols-4">
        <Tile label="Signed (documents)" value={formatEur(view.totals.signed)} />
        <Tile label="In the CRM" value={formatEur(view.totals.inCrm)} />
        <Tile label="Gap" value={formatEur(view.totals.gap)} hint="signed but not in the CRM" />
        <Tile label="Open pipeline" value={formatEur(view.totals.pipeline)} hint="verbal or forecast" />
      </div>

      <GapBar deals={view.deals} />

      <div className="grid gap-4 lg:grid-cols-[3fr_2fr]">
        <ul className="divide-y" style={{ borderTop: "1px solid var(--viz-grid)" }} aria-label="Deals">
          {view.deals.map((d, i) => (
            <li key={`${d.deal.customer}-${i}`} style={{ borderColor: "var(--viz-grid)" }}>
              <button
                type="button" aria-pressed={i === selected}
                onClick={() => setPick({ state: agent.state, index: i })}
                className="flex w-full flex-wrap items-center justify-between gap-x-4 gap-y-1 px-2 py-2.5 text-left text-sm"
                style={i === selected ? { background: "var(--viz-grid)" } : undefined}
              >
                <span>
                  <span className="font-medium">{d.deal.customer}</span>
                  <span style={{ color: "var(--viz-ink-2)" }}> · {d.deal.region ?? "n/a"} · {d.deal.stage} · {d.deal.date}</span>
                </span>
                <span className="flex items-center gap-4">
                  <span className="tabular-nums">{formatEur(d.deal.amount)}</span>
                  <StatusBadge status={d.status} />
                </span>
              </button>
            </li>
          ))}
        </ul>
        {deal && <SourcePane view={view} deal={deal} />}
      </div>
    </section>
  );
}
