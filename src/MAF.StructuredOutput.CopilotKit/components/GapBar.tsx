import type { DealView } from "@/lib/audit";
import { formatEur } from "@/lib/format";
import { statusColor } from "./StatusBadge";

/** Splits the signed amount into what the CRM has right, what it has wrong and what it lacks. Verified signed deals only. */
export function GapBar({ deals }: { deals: DealView[] }) {
  const signed = deals.filter((d) => d.problems.length === 0 && d.deal.stage === "signed");
  const segments = [
    { status: "match" as const, label: "Matches CRM", value: signed.reduce((s, d) => s + (d.crmAmount ?? 0), 0) },
    { status: "conflict" as const, label: "Differs from CRM", value: signed.filter((d) => d.status === "conflict").reduce((s, d) => s + d.deal.amount - (d.crmAmount ?? 0), 0) },
    { status: "missing" as const, label: "Missing in CRM", value: signed.filter((d) => d.status === "missing").reduce((s, d) => s + d.deal.amount, 0) },
  ].filter((s) => s.value > 0);
  const total = segments.reduce((s, x) => s + x.value, 0);
  if (total === 0) return null;

  return (
    <figure className="my-4">
      <div
        role="img" aria-label={segments.map((s) => `${s.label}: ${formatEur(s.value)}`).join(", ")}
        className="flex h-4 overflow-hidden rounded-full" style={{ background: "var(--viz-grid)" }}
      >
        {segments.map((s) => (
          <div key={s.status} style={{ width: `${(s.value / total) * 100}%`, background: statusColor(s.status), transition: "width 300ms" }} />
        ))}
      </div>
      <figcaption className="mt-2 flex flex-wrap gap-x-5 gap-y-1 text-sm" style={{ color: "var(--viz-ink-2)" }}>
        {segments.map((s) => (
          <span key={s.status} className="inline-flex items-center gap-1.5">
            <span aria-hidden className="inline-block h-2.5 w-2.5 rounded-sm" style={{ background: statusColor(s.status) }} />
            {s.label} <span className="tabular-nums" style={{ color: "var(--viz-ink)" }}>{formatEur(s.value)}</span>
          </span>
        ))}
      </figcaption>
    </figure>
  );
}
