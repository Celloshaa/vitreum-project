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
