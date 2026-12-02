import type { ReactNode } from "react";

export function Kpi({ label, value, hint, tone = "default" }: { label: string; value: ReactNode; hint?: string; tone?: "default" | "warn" }) {
  return (
    <div className="rounded-xl border border-slate-200 bg-white p-4 shadow-sm">
      <p className="text-sm font-medium text-slate-500">{label}</p>
      <p className={`mt-1 text-3xl font-semibold ${tone === "warn" ? "text-amber-600" : "text-slate-900"}`}>{value}</p>
      {hint && <p className="mt-1 text-xs text-slate-500">{hint}</p>}
    </div>
  );
}

export interface BarDatum {
  label: string;
  value: number;
  /** Optional text shown instead of the raw number. */
  display?: string;
}

/** Horizontal bars scaled to `max` (defaults to the largest value). */
export function BarList({ data, max, emptyMessage = "No data." }: { data: BarDatum[]; max?: number; emptyMessage?: string }) {
  if (data.length === 0) return <p className="text-sm text-slate-500">{emptyMessage}</p>;
  const ceiling = max ?? Math.max(...data.map((d) => d.value), 1);
  return (
    <ul className="space-y-3">
      {data.map((d) => (
        <li key={d.label}>
          <div className="flex justify-between text-sm">
            <span className="truncate text-slate-700">{d.label}</span>
            <span className="ml-2 font-medium tabular-nums">{d.display ?? d.value}</span>
          </div>
          <div className="mt-1 h-2 rounded-full bg-slate-100" role="img" aria-label={`${d.label}: ${d.display ?? d.value}`}>
            <div className="h-2 rounded-full bg-indigo-500" style={{ width: `${Math.min(100, (d.value / ceiling) * 100)}%` }} />
          </div>
        </li>
      ))}
    </ul>
  );
}

export interface StackedSeries {
  name: string;
  color: string;
}

/** Stacked columns, one per point; `values` lines up with `series`. */
export function StackedColumns({ points, series, height = 160 }: { points: { label: string; values: number[] }[]; series: StackedSeries[]; height?: number }) {
  if (points.length === 0) return <p className="text-sm text-slate-500">No data.</p>;
  const totals = points.map((p) => p.values.reduce((a, b) => a + b, 0));
  const ceiling = Math.max(...totals, 1);
  const barWidth = 100 / points.length;
  return (
    <div>
      <svg viewBox={`0 0 100 ${height / 4}`} preserveAspectRatio="none" className="w-full" style={{ height }} role="img" aria-label="Stacked column chart">
        {points.map((p, i) => {
          let offset = height / 4;
          return p.values.map((v, s) => {
            const h = (v / ceiling) * (height / 4 - 2);
            offset -= h;
            return <rect key={`${i}-${s}`} x={i * barWidth + barWidth * 0.15} y={offset} width={barWidth * 0.7} height={h} fill={series[s].color} />;
          });
        })}
      </svg>
      <div className="mt-1 flex justify-between text-[10px] text-slate-500">
        <span>{points[0].label}</span>
        <span>{points[points.length - 1].label}</span>
      </div>
      <ul className="mt-2 flex flex-wrap gap-x-4 gap-y-1 text-xs text-slate-600">
        {series.map((s) => (
          <li key={s.name} className="flex items-center gap-1.5">
            <span className="inline-block h-2.5 w-2.5 rounded-sm" style={{ background: s.color }} />
            {s.name}
          </li>
        ))}
      </ul>
    </div>
  );
}
