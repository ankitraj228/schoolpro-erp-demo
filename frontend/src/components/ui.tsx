import type { ButtonHTMLAttributes, ReactNode } from "react";

const kinds = {
  primary: "bg-emerald-700 text-white hover:bg-emerald-800",
  ghost: "border border-stone-300 bg-white text-stone-800 hover:bg-stone-50",
  danger: "bg-rose-700 text-white hover:bg-rose-800",
};

export function Button({
  children,
  kind = "primary",
  className = "",
  ...props
}: ButtonHTMLAttributes<HTMLButtonElement> & { kind?: keyof typeof kinds }) {
  return (
    <button
      className={`app-button app-button-${kind} rounded px-3 py-2 text-sm font-medium disabled:opacity-50 ${kinds[kind]} ${className}`}
      {...props}
    >
      {children}
    </button>
  );
}

export function Field({ label, children }: { label: string; children: ReactNode }) {
  return (
    <label className="app-field grid gap-1 text-sm">
      <span className="text-stone-600">{label}</span>
      {children}
    </label>
  );
}

export const inputClass = "w-full rounded border border-stone-300 bg-white px-3 py-2 text-sm";

export function Card({ title, children, action, className = "" }: { title?: string; action?: ReactNode; children: ReactNode; className?: string }) {
  return (
    <section className={`app-card rounded-lg border border-stone-200 bg-white p-4 shadow-sm ${className}`}>
      {title ? (
        <div className="mb-3 flex items-center justify-between gap-3">
          <h2 className="text-base font-semibold text-stone-900">{title}</h2>
          {action}
        </div>
      ) : null}
      {children}
    </section>
  );
}

export function Notice({ children }: { children: ReactNode }) {
  return <p className="app-notice rounded bg-rose-50 px-3 py-2 text-sm text-rose-800">{children}</p>;
}

export function Badge({ value }: { value: string }) {
  const tone =
    value === "Present" || value === "Paid"
      ? "bg-emerald-100 text-emerald-800"
      : value === "Absent" || value === "Pending"
        ? "bg-rose-100 text-rose-800"
        : value === "Late"
          ? "bg-amber-100 text-amber-800"
          : "bg-stone-100 text-stone-600";
  return <span className={`app-badge rounded px-2 py-0.5 text-xs font-medium ${tone}`}>{value || "Unmarked"}</span>;
}
