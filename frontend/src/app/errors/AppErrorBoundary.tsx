import { Component, type ErrorInfo, type ReactNode } from "react";

type Props = {
  children: ReactNode;
};

type State = {
  failed: boolean;
};

export class AppErrorBoundary extends Component<Props, State> {
  state: State = { failed: false };

  static getDerivedStateFromError(): State {
    return { failed: true };
  }

  componentDidCatch(error: Error, info: ErrorInfo) {
    console.error("Frontend render failure", error, info.componentStack);
  }

  render() {
    if (this.state.failed) {
      return (
        <main className="grid min-h-screen place-items-center p-6">
          <section className="max-w-md rounded-xl border border-danger/30 bg-danger/10 p-5">
            <h1 className="text-lg font-semibold">Vitreum could not render this view.</h1>
            <p className="mt-2 text-sm text-foreground/70">
              Reload the page. API failures are tracked separately with their server trace reference.
            </p>
          </section>
        </main>
      );
    }

    return this.props.children;
  }
}
