import type { Status } from "@/lib/audit";

// Status never rides on color alone: every status has its own icon and label.
const STATUS: Record<Status, { label: string; color: string; icon: string }> = {
  match: { label: "Matches CRM", color: "var(--viz-good)", icon: "M2.5 7.5l3 3 6-7" },
  conflict: { label: "Differs from CRM", color: "var(--viz-s4)", icon: "M7 3v5M7 11v.01" },
  missing: { label: "Missing in CRM", color: "var(--viz-critical)", icon: "M7 3v8M3 7h8" },
  unsigned: { label: "Not signed yet", color: "var(--viz-ink-2)", icon: "M3 7h8" },
  unverified: { label: "Check failed", color: "var(--viz-critical)", icon: "M3 3l8 8M11 3l-8 8" },
};

export const statusColor = (status: Status) => STATUS[status].color;

export function StatusBadge({ status }: { status: Status }) {
  const { label, color, icon } = STATUS[status];
  return (
    <span className="inline-flex items-center gap-1.5 whitespace-nowrap text-sm">
      <svg aria-hidden width="14" height="14" viewBox="0 0 14 14" fill="none" stroke={color} strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
        <path d={icon} />
      </svg>
      {label}
    </span>
  );
}
