import { z } from "zod";

/**
 * Mirrors the C# `AuditView` (MAF.StructuredOutput.AGUIServer/Contract.cs), which the server publishes as the
 * AG-UI shared state (STATE_SNAPSHOT, camelCase). The server sends it only after its checks and the CRM comparison,
 * and only when the audit changes, so the state is always one complete, checked audit.
 */
export const stages = ["signed", "verbal", "forecast"] as const;
export const statuses = ["match", "conflict", "missing", "unsigned", "unverified"] as const;

export type Stage = (typeof stages)[number];
export type Status = (typeof statuses)[number];

const dealSchema = z.object({
  customer: z.string(),
  region: z.string().nullable(),
  stage: z.enum(stages),
  amount: z.number(),
  currency: z.string(),
  date: z.string(),
  evidence: z.string(),
});

const dealViewSchema = z.object({
  deal: dealSchema,
  source: z.string().nullable(),
  start: z.number().nullable(),
  length: z.number().nullable(),
  crmAmount: z.number().nullable(),
  status: z.enum(statuses),
  problems: z.array(z.string()),
});

export const auditViewSchema = z.object({
  period: z.object({ from: z.string(), to: z.string() }),
  totals: z.object({ signed: z.number(), inCrm: z.number(), gap: z.number(), pipeline: z.number() }),
  deals: z.array(dealViewSchema),
  documents: z.array(z.object({ name: z.string(), text: z.string() })),
});

export type DealView = z.infer<typeof dealViewSchema>;
export type AuditView = z.infer<typeof auditViewSchema>;
