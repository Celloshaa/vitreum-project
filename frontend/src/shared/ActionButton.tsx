import type { ButtonHTMLAttributes, ReactNode } from "react";

type Props = {
  children: ReactNode;
  quiet?: boolean;
  tone?: "dark" | "light";
} & Pick<ButtonHTMLAttributes<HTMLButtonElement>, "disabled" | "onClick" | "type" | "value">;

export function ActionButton({ children, disabled, onClick, quiet = false, tone = "dark", type = "button", value }: Props) {
  const style = tone === "light"
    ? quiet
      ? "border-zinc-300 bg-white text-zinc-900 hover:bg-zinc-50"
      : "border-zinc-900 bg-zinc-900 text-white hover:bg-zinc-800"
    : quiet
      ? "border-white/20 bg-white/[0.06] text-foreground hover:border-white/30 hover:bg-white/[0.10]"
      : "border-white/20 bg-white text-black hover:bg-white/90";

  return (
    <button
      className={`rounded-xl border px-4 py-2.5 text-sm font-medium transition focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-accent/40 disabled:cursor-not-allowed disabled:opacity-50 ${style}`}
      disabled={disabled}
      onClick={onClick}
      type={type}
      value={value}
    >
      {children}
    </button>
  );
}
