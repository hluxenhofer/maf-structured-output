"use client";

import { useDefaultRenderTool } from "@copilotkit/react-core/v2";

const LABELS: Record<string, (args: Record<string, unknown>) => string> = {
  list_documents: () => "Listing the documents",
  read_document: (a) => `Reading ${typeof a.fileName === "string" ? a.fileName : "a document"}`,
};

/** Draws the agent's backend tool calls in the chat: one quiet row per call, no raw arguments or results. */
export function useToolCallRenderer() {
  useDefaultRenderTool({
    group: true, // join the chat's tool-call groups ("Used 3 tools")
    render: ({ name, status, parameters }) => {
      const args = (parameters ?? {}) as Record<string, unknown>;
      const label = LABELS[name]?.(args) ?? name;
      const done = status === "complete";
      return (
        <div className="flex items-center gap-2 py-0.5 text-sm" role="status">
          {done ? (
            <svg aria-hidden width="14" height="14" viewBox="0 0 14 14" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
              <path d="M2.5 7.5l3 3 6-7" />
            </svg>
          ) : (
            <svg aria-hidden width="14" height="14" viewBox="0 0 14 14" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" className="animate-spin motion-reduce:animate-none">
              <path d="M7 1.5a5.5 5.5 0 1 0 5.5 5.5" />
            </svg>
          )}
          <span>{label}{done ? "" : "…"}</span>
        </div>
      );
    },
  });
}
