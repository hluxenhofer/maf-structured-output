const money = new Intl.NumberFormat("en-US", { style: "currency", currency: "EUR", minimumFractionDigits: 0, maximumFractionDigits: 2 });

/** The audit is EUR only: the server flags every other currency. */
export const formatEur = (value: number) => money.format(value);
