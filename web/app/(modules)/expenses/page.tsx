"use client";

import { useState, type FormEvent } from "react";
import { describeError } from "@/lib/api";
import { useToast } from "@/components/toast";
import { Button, Card, EmptyState, ErrorAlert, Field, PageHeader, Spinner, StatusBadge, Table, cellClass, inputClass } from "@/components/ui";
import { ActingBar, Dialog, FormErrors, NeedActingEmployee, Pager, Tabs, useEmployeeContext, type EmployeeContext } from "@/components/modules/shared";
import {
  MAX_AMOUNT,
  RECEIPT_REQUIRED_ABOVE,
  expenseApi,
  expenseCategories,
  expenseStatuses,
  type Expense,
} from "@/lib/modules/expenses";
import { formatDate, formatDateTime, formatMoney, todayIso } from "@/lib/modules/format";
import { useDepsQuery } from "@/lib/modules/use-module-query";

type Tab = "submit" | "mine" | "review" | "summary";

function SubmitForm({ employeeId, onDone }: { employeeId: string; onDone: () => void }) {
  const toast = useToast();
  const [category, setCategory] = useState(expenseCategories[0]);
  const [amount, setAmount] = useState("");
  const [currency, setCurrency] = useState("USD");
  const [date, setDate] = useState(todayIso());
  const [description, setDescription] = useState("");
  const [receipt, setReceipt] = useState("");
  const [errors, setErrors] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const problems: string[] = [];
    const value = Number(amount);
    if (category.trim() === "" || category.length > 100) problems.push("Category is required (max 100 characters).");
    if (amount.trim() === "" || !Number.isFinite(value) || value <= 0 || value > MAX_AMOUNT) {
      problems.push(`Amount must be greater than 0 and at most ${MAX_AMOUNT}.`);
    } else if (!/^\d+(\.\d{1,2})?$/.test(amount.trim())) {
      problems.push("Amount may have at most 2 decimal places.");
    }
    if (!/^[A-Za-z]{3}$/.test(currency.trim())) problems.push("Currency must be a 3-letter code such as USD.");
    if (date === "") problems.push("Expense date is required.");
    else if (date > new Date(Date.now() + 86_400_000).toISOString().slice(0, 10)) problems.push("Expense date cannot be in the future.");
    if (description.length > 900) problems.push("Description cannot exceed 900 characters.");
    const ref = receipt.trim();
    if (ref.length > 500) problems.push("Receipt reference cannot exceed 500 characters.");
    if (ref === "" && value > RECEIPT_REQUIRED_ABOVE) problems.push(`A receipt reference is required for claims above ${RECEIPT_REQUIRED_ABOVE}.`);
    if (/^https?:\/\//i.test(ref)) {
      try {
        new URL(ref);
      } catch {
        problems.push("Receipt reference looks like a URL but is not valid.");
      }
    }
    setErrors(problems);
    if (problems.length > 0) return;

    setBusy(true);
    try {
      await expenseApi.submit({
        employeeId,
        category: category.trim(),
        amount: value,
        currency: currency.trim().toUpperCase(),
        expenseDate: date,
        description: description.trim() || null,
        receiptReference: ref || null,
      });
      toast.success("Expense claim submitted.");
      setAmount("");
      setDescription("");
      setReceipt("");
      onDone();
    } catch (cause) {
      const d = describeError(cause);
      setErrors([d.detail ?? d.title]);
    } finally {
      setBusy(false);
    }
  }

  return (
    <Card title="Submit an expense claim">
      <form onSubmit={onSubmit} noValidate className="grid gap-4 sm:grid-cols-2">
        <Field label="Category" htmlFor="exp-category">
          <input id="exp-category" list="exp-categories" maxLength={100} className={inputClass} value={category} onChange={(e) => setCategory(e.target.value)} />
          <datalist id="exp-categories">
            {expenseCategories.map((c) => (
              <option key={c} value={c} />
            ))}
          </datalist>
        </Field>
        <Field label="Expense date" htmlFor="exp-date">
          <input id="exp-date" type="date" className={inputClass} value={date} onChange={(e) => setDate(e.target.value)} />
        </Field>
        <Field label="Amount" htmlFor="exp-amount">
          <input id="exp-amount" inputMode="decimal" className={inputClass} value={amount} onChange={(e) => setAmount(e.target.value)} />
        </Field>
        <Field label="Currency" htmlFor="exp-currency" hint="3-letter ISO code">
          <input id="exp-currency" maxLength={3} className={`${inputClass} uppercase`} value={currency} onChange={(e) => setCurrency(e.target.value)} />
        </Field>
        <div className="sm:col-span-2">
          <Field label="Receipt reference" htmlFor="exp-receipt" hint={`Required for claims above ${RECEIPT_REQUIRED_ABOVE}. A receipt number or http(s) link.`}>
            <input id="exp-receipt" maxLength={500} className={inputClass} value={receipt} onChange={(e) => setReceipt(e.target.value)} />
          </Field>
        </div>
        <div className="sm:col-span-2">
          <Field label="Description" htmlFor="exp-desc">
            <textarea id="exp-desc" rows={3} maxLength={900} className={inputClass} value={description} onChange={(e) => setDescription(e.target.value)} />
          </Field>
        </div>
        <div className="sm:col-span-2">
          <FormErrors errors={errors} />
          <Button type="submit" disabled={busy}>
            {busy ? "Submitting…" : "Submit claim"}
          </Button>
        </div>
      </form>
    </Card>
  );
}

function HistoryButton({ expense, ctx }: { expense: Expense; ctx: EmployeeContext }) {
  const [open, setOpen] = useState(false);
  return (
    <>
      <Button variant="secondary" onClick={() => setOpen(true)}>
        History
      </Button>
      <Dialog open={open} title="Approval history" onClose={() => setOpen(false)}>
        <HistoryList expenseId={expense.id} ctx={ctx} />
      </Dialog>
    </>
  );
}

function HistoryList({ expenseId, ctx }: { expenseId: string; ctx: EmployeeContext }) {
  const q = useDepsQuery(() => expenseApi.history(expenseId), [expenseId]);
  if (q.loading && !q.data) return <Spinner />;
  if (q.error) return <ErrorAlert error={q.error} onRetry={q.reload} />;
  if (!q.data || q.data.length === 0) return <EmptyState message="No history yet." />;
  return (
    <ol className="space-y-2 text-sm">
      {q.data.map((h) => (
        <li key={h.id}>
          <span className="font-medium">{h.action}</span> by {ctx.nameOf(h.actorId)}
          <span className="text-xs text-slate-500"> · {formatDateTime(h.createdAt)}</span>
          {h.reason && <p className="text-slate-600">{h.reason}</p>}
        </li>
      ))}
    </ol>
  );
}

function ClaimsTable({ rows, ctx, actions }: { rows: Expense[]; ctx: EmployeeContext; actions?: (e: Expense) => React.ReactNode }) {
  if (rows.length === 0) return <EmptyState message="No claims to show." />;
  return (
    <Table headers={["Date", "Employee", "Category", "Amount", "Receipt", "Status", "Actions"]}>
      {rows.map((e) => (
        <tr key={e.id}>
          <td className={cellClass}>{formatDate(e.expenseDate)}</td>
          <td className={cellClass}>{ctx.nameOf(e.employeeId)}</td>
          <td className={cellClass}>{e.category}</td>
          <td className={cellClass}>{formatMoney(e.amount, e.currency)}</td>
          <td className={`${cellClass} max-w-48 truncate`}>{e.receiptReference ?? "—"}</td>
          <td className={cellClass}>
            <StatusBadge status={e.status} />
            {e.status === "Rejected" && e.rejectionReason && <p className="mt-1 max-w-48 text-xs text-slate-500">Reason: {e.rejectionReason}</p>}
            {e.reimbursedAt && <p className="mt-1 text-xs text-slate-500">Paid {formatDate(e.reimbursedAt)}</p>}
          </td>
          <td className={cellClass}>
            <HistoryButton expense={e} ctx={ctx} />
            {actions?.(e)}
          </td>
        </tr>
      ))}
    </Table>
  );
}

function MyClaims({ ctx, refreshKey }: { ctx: EmployeeContext; refreshKey: number }) {
  const [status, setStatus] = useState("");
  const [page, setPage] = useState(1);
  const q = useDepsQuery(() => expenseApi.mine(status, page, 20), [status, page, refreshKey, ctx.actingId]);
  return (
    <Card title="My claims">
      <div className="mb-4 max-w-xs">
        <Field label="Status" htmlFor="mine-status">
          <select id="mine-status" className={inputClass} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
            <option value="">All</option>
            {expenseStatuses.map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </Field>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data && (
        <>
          <ClaimsTable rows={q.data.items} ctx={ctx} />
          <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
        </>
      )}
    </Card>
  );
}

function ReviewQueue({ ctx }: { ctx: EmployeeContext }) {
  const toast = useToast();
  const [status, setStatus] = useState("Submitted");
  const [page, setPage] = useState(1);
  const [rejecting, setRejecting] = useState<Expense | null>(null);
  const [reason, setReason] = useState("");
  const [reasonError, setReasonError] = useState<string | null>(null);
  const [busyId, setBusyId] = useState<string | null>(null);
  const q = useDepsQuery(() => expenseApi.list(status, page, 20), [status, page, ctx.actingId]);

  async function run(id: string, action: () => Promise<unknown>, done: string) {
    setBusyId(id);
    try {
      await action();
      toast.success(done);
      q.reload();
    } catch (cause) {
      toast.error(cause);
    } finally {
      setBusyId(null);
    }
  }

  async function confirmReject() {
    if (!rejecting) return;
    const text = reason.trim();
    if (text === "") return setReasonError("A reason is required.");
    if (text.length > 500) return setReasonError("Reason cannot exceed 500 characters.");
    const target = rejecting;
    setRejecting(null);
    setReason("");
    setReasonError(null);
    await run(target.id, () => expenseApi.reject(target.id, text), "Claim rejected.");
  }

  return (
    <Card title="Review queue">
      <p className="mb-3 text-sm text-slate-600">Managers cannot review or reimburse their own claims; the API enforces this.</p>
      <div className="mb-4 max-w-xs">
        <Field label="Status" htmlFor="rev-status">
          <select id="rev-status" className={inputClass} value={status} onChange={(e) => { setStatus(e.target.value); setPage(1); }}>
            <option value="">All</option>
            {expenseStatuses.map((s) => (
              <option key={s}>{s}</option>
            ))}
          </select>
        </Field>
      </div>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data && (
        <>
          <ClaimsTable
            rows={q.data.items}
            ctx={ctx}
            actions={(e) => (
              <div className="flex gap-2">
                {e.status === "Submitted" && (
                  <>
                    <Button disabled={busyId === e.id} onClick={() => run(e.id, () => expenseApi.approve(e.id), "Claim approved.")}>
                      Approve
                    </Button>
                    <Button variant="danger" disabled={busyId === e.id} onClick={() => setRejecting(e)}>
                      Reject
                    </Button>
                  </>
                )}
                {e.status === "Approved" && (
                  <Button
                    variant="secondary"
                    disabled={busyId === e.id}
                    onClick={() => run(e.id, () => expenseApi.reimburse(e.id, `reimburse-${e.id}`), "Marked as reimbursed.")}
                  >
                    Mark reimbursed
                  </Button>
                )}
              </div>
            )}
          />
          <Pager page={q.data.page} pageSize={q.data.pageSize} total={q.data.total} onPage={setPage} />
        </>
      )}
      {rejecting && (
        <Dialog open title="Reject claim" onClose={() => setRejecting(null)}>
          <Field label="Reason" htmlFor="rej-reason" error={reasonError}>
            <textarea id="rej-reason" rows={3} maxLength={500} className={inputClass} value={reason} onChange={(e) => setReason(e.target.value)} />
          </Field>
          <div className="mt-4 flex justify-end gap-2">
            <Button variant="secondary" onClick={() => setRejecting(null)}>
              Cancel
            </Button>
            <Button variant="danger" onClick={confirmReject}>
              Reject claim
            </Button>
          </div>
        </Dialog>
      )}
    </Card>
  );
}

function Summary() {
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const q = useDepsQuery(() => expenseApi.summary(from, to), [from, to]);
  return (
    <Card title="Summary">
      <div className="mb-4 grid gap-4 sm:grid-cols-2">
        <Field label="From" htmlFor="sum-from">
          <input id="sum-from" type="date" className={inputClass} value={from} onChange={(e) => setFrom(e.target.value)} />
        </Field>
        <Field label="To" htmlFor="sum-to">
          <input id="sum-to" type="date" className={inputClass} value={to} onChange={(e) => setTo(e.target.value)} />
        </Field>
      </div>
      <p className="mb-3 text-xs text-slate-500">Totals are per currency and never summed across currencies.</p>
      {q.loading && !q.data && <Spinner />}
      {q.error && <ErrorAlert error={q.error} onRetry={q.reload} />}
      {q.data && (
        <div className="grid gap-6 lg:grid-cols-2">
          <div>
            <h3 className="mb-2 text-sm font-semibold">By status</h3>
            {q.data.byStatus.length === 0 ? (
              <EmptyState message="No claims in this period." />
            ) : (
              <Table headers={["Status", "Currency", "Count", "Total"]}>
                {q.data.byStatus.map((r) => (
                  <tr key={`${r.status}-${r.currency}`}>
                    <td className={cellClass}><StatusBadge status={r.status} /></td>
                    <td className={cellClass}>{r.currency}</td>
                    <td className={cellClass}>{r.count}</td>
                    <td className={cellClass}>{formatMoney(r.total, r.currency)}</td>
                  </tr>
                ))}
              </Table>
            )}
          </div>
          <div>
            <h3 className="mb-2 text-sm font-semibold">By category</h3>
            {q.data.byCategory.length === 0 ? (
              <EmptyState message="No claims in this period." />
            ) : (
              <Table headers={["Category", "Currency", "Count", "Total"]}>
                {q.data.byCategory.map((r) => (
                  <tr key={`${r.category}-${r.currency}`}>
                    <td className={cellClass}>{r.category}</td>
                    <td className={cellClass}>{r.currency}</td>
                    <td className={cellClass}>{r.count}</td>
                    <td className={cellClass}>{formatMoney(r.total, r.currency)}</td>
                  </tr>
                ))}
              </Table>
            )}
          </div>
        </div>
      )}
    </Card>
  );
}

export default function ExpensesPage() {
  const ctx = useEmployeeContext();
  const [tab, setTab] = useState<Tab>("submit");
  const [refreshKey, setRefreshKey] = useState(0);

  return (
    <>
      <PageHeader title="Expenses" subtitle="Submit claims and review them." />
      <ActingBar ctx={ctx} />
      <Tabs
        label="Expense sections"
        value={tab}
        onChange={setTab}
        tabs={[
          { id: "submit", label: "Submit claim" },
          { id: "mine", label: "My claims" },
          { id: "review", label: "Review queue (manager)" },
          { id: "summary", label: "Summary (manager)" },
        ]}
      />
      {tab === "summary" ? (
        <Summary />
      ) : !ctx.actingId ? (
        <NeedActingEmployee what="use expenses" />
      ) : tab === "submit" ? (
        <SubmitForm key={ctx.actingId} employeeId={ctx.actingId} onDone={() => setRefreshKey((k) => k + 1)} />
      ) : tab === "mine" ? (
        <MyClaims ctx={ctx} refreshKey={refreshKey} />
      ) : (
        <ReviewQueue ctx={ctx} />
      )}
    </>
  );
}
