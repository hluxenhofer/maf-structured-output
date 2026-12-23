"use client";

import { useEffect, useRef } from "react";
import type { AuditView, DealView } from "@/lib/audit";
import { formatEur } from "@/lib/format";
import { StatusBadge } from "./StatusBadge";

/**
 * The proof next to the claim: the original document text with the quote the model gave highlighted.
 * The server found the quote in the file and sent its position, so the UI does no searching of its own.
 */
export function SourcePane({ view, deal }: { view: AuditView; deal: DealView }) {
  const mark = useRef<HTMLElement>(null);
  const document = view.documents.find((d) => d.name === deal.source);
  const located = document && deal.start !== null && deal.length !== null;

  useEffect(() => {
    mark.current?.scrollIntoView({ block: "nearest" });
  }, [deal]);

  return (
    <aside aria-label="Source of the selected deal" className="rounded-lg p-4" style={{ border: "1px solid var(--viz-border)" }}>
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h3 className="text-sm font-semibold">{deal.deal.customer}</h3>
        <StatusBadge status={deal.status} />
      </div>

      {deal.status === "conflict" && deal.crmAmount !== null && (
        <p className="mt-2 text-sm">
          The documents say <strong>{formatEur(deal.deal.amount)}</strong>, the CRM says <strong>{formatEur(deal.crmAmount)}</strong>.
        </p>
      )}
      {deal.status === "missing" && <p className="mt-2 text-sm">The CRM has no record for this customer.</p>}
      {deal.problems.map((p) => (
        <p key={p} className="mt-2 text-sm">⚠ {p}</p>
      ))}

      <p className="mt-3 text-xs uppercase tracking-wide" style={{ color: "var(--viz-ink-2)" }}>
        {document ? document.name : "No source"}
      </p>
      {located ? (
        <pre className="mt-1 max-h-72 overflow-auto whitespace-pre-wrap break-words text-sm leading-relaxed" style={{ fontFamily: "inherit" }}>
          {document.text.slice(0, deal.start!)}
          <mark ref={mark} className="rounded-sm px-0.5 font-semibold" style={{ background: "var(--viz-mark)", color: "inherit" }}>
            {document.text.slice(deal.start!, deal.start! + deal.length!)}
          </mark>
          {document.text.slice(deal.start! + deal.length!)}
        </pre>
      ) : (
        <p className="mt-1 text-sm" style={{ color: "var(--viz-ink-2)" }}>
          No document contains the model&apos;s quote: <q>{deal.deal.evidence}</q>
        </p>
      )}
    </aside>
  );
}
