import { SystemStatusCard } from "@/features/system/SystemStatusCard";

export function App() {
  return (
    <main className="min-h-screen px-4 py-10 sm:px-6 lg:px-8">
      <div className="mx-auto flex w-full max-w-5xl flex-col gap-8">
        <header className="space-y-2">
          <p className="text-sm font-medium text-accent">Vitreum</p>
          <h1 className="text-3xl font-semibold tracking-tight sm:text-4xl">
            Business control plane
          </h1>
          <p className="max-w-2xl text-sm text-foreground/65 sm:text-base">
            The rewritten dashboard is moving onto the locked modular architecture.
          </p>
        </header>

        <section aria-label="System status">
          <SystemStatusCard />
        </section>
      </div>
    </main>
  );
}
