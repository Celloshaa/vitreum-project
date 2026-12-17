import type { ReactNode } from "react";

export function LoadingIndicator({ message }: { message: string }) {
  return (
    <div className="flex items-center justify-center gap-3 text-sm text-foreground/70" role="status" aria-live="polite">
      <span
        aria-hidden="true"
        className="size-4 animate-spin rounded-full border-2 border-current border-t-transparent"
      />
      <span>{message}</span>
    </div>
  );
}

export function LoadingScreen({ message = "Loading Vitreum…" }: { message?: string }) {
  return (
    <main className="grid min-h-screen place-items-center px-4 py-12" aria-busy="true">
      <LoadingIndicator message={message} />
    </main>
  );
}

export function TopProgressBar({
  label,
  className
}: {
  label: string;
  className?: string;
}) {
  return (
    <div
      aria-label={label}
      className={`vitreum-progress-track${className ? ` ${className}` : ""}`}
      role="progressbar"
    >
      <div className="vitreum-progress-bar" />
    </div>
  );
}

export function LoadingStatus({
  title,
  description,
  showSpinner = false
}: {
  title: string;
  description?: ReactNode;
  showSpinner?: boolean;
}) {
  return (
    <div
      aria-live="polite"
      className="mx-auto flex min-h-[60vh] max-w-xl flex-col items-center justify-center px-6 text-center"
      role="status"
    >
      {showSpinner ? (
        <div className="size-12 animate-spin rounded-full border-2 border-accent/25 border-t-accent" aria-hidden="true" />
      ) : null}
      <h1 className={`text-2xl font-semibold tracking-tight${showSpinner ? " mt-5" : ""}`}>{title}</h1>
      {description ? (
        <p className="mt-3 text-sm leading-6 text-foreground/60">{description}</p>
      ) : null}
    </div>
  );
}

export function FullPageLoading({
  progressLabel,
  title,
  description
}: {
  progressLabel: string;
  title: string;
  description?: ReactNode;
}) {
  return (
    <div className="fixed inset-0 z-50 bg-background">
      <TopProgressBar label={progressLabel} />
      <div
        aria-live="polite"
        className="flex h-full flex-col items-center justify-center gap-2 px-6 text-center"
        role="status"
      >
        <p className="text-sm font-medium text-foreground/80">{title}</p>
        {description ? (
          <p className="text-sm leading-6 text-foreground/55">{description}</p>
        ) : null}
      </div>
    </div>
  );
}
