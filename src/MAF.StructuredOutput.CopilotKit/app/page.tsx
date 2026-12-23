"use client";

import { CopilotSidebar } from "@copilotkit/react-core/v2";
import { AuditBoard } from "@/components/AuditBoard";
import { useToolCallRenderer } from "@/components/useToolCallRenderer";

export default function Page() {
  useToolCallRenderer();
  return (
    <main>
      <h1 className="p-6 text-2xl font-semibold">Sales inbox auditor</h1>
      <AuditBoard />
      <CopilotSidebar />
    </main>
  );
}
