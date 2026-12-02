"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useEffect, useRef, useState } from "react";
import { api, type Employee } from "@/lib/api";
import { fullName, useDebounced } from "@/lib/hooks";

export function GlobalSearch() {
  const router = useRouter();
  const [text, setText] = useState("");
  const [results, setResults] = useState<Employee[]>([]);
  const [open, setOpen] = useState(false);
  const [failed, setFailed] = useState(false);
  const container = useRef<HTMLDivElement>(null);
  const query = useDebounced(text.trim(), 300);

  useEffect(() => {
    if (query.length < 2) return;
    let cancelled = false;
    api
      .searchEmployees({ search: query, page: 1, pageSize: 6 })
      .then((page) => {
        if (cancelled) return;
        setResults(page.items);
        setFailed(false);
      })
      .catch(() => {
        if (!cancelled) setFailed(true);
      });
    return () => {
      cancelled = true;
    };
  }, [query]);

  useEffect(() => {
    function onClick(event: MouseEvent) {
      if (!container.current?.contains(event.target as Node)) setOpen(false);
    }
    document.addEventListener("mousedown", onClick);
    return () => document.removeEventListener("mousedown", onClick);
  }, []);

  const showPanel = open && query.length >= 2;

  return (
    <div ref={container} className="relative w-full max-w-xs">
      <label htmlFor="global-search" className="sr-only">
        Search employees
      </label>
      <input
        id="global-search"
        type="search"
        autoComplete="off"
        placeholder="Search employees…"
        value={text}
        onChange={(e) => {
          setText(e.target.value);
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
        onKeyDown={(e) => {
          if (e.key === "Escape") setOpen(false);
          if (e.key === "Enter" && text.trim()) {
            setOpen(false);
            router.push(`/employees?search=${encodeURIComponent(text.trim())}`);
          }
        }}
        className="w-full rounded-lg border border-slate-300 bg-white px-3 py-1.5 text-sm text-slate-900"
      />
      {showPanel && (
        <ul className="absolute z-30 mt-1 w-full rounded-lg border border-slate-200 bg-white py-1 text-sm shadow-lg">
          {failed && <li className="px-3 py-2 text-red-700">Search is unavailable.</li>}
          {!failed && results.length === 0 && <li className="px-3 py-2 text-slate-500">No matches.</li>}
          {!failed &&
            results.map((e) => (
              <li key={e.id}>
                <Link href={`/employees/${e.id}`} onClick={() => setOpen(false)} className="block px-3 py-2 hover:bg-slate-100">
                  <span className="font-medium">{fullName(e)}</span>
                  <span className="ml-2 text-slate-500">{e.code}</span>
                </Link>
              </li>
            ))}
        </ul>
      )}
    </div>
  );
}
