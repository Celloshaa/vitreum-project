import { QueryClient, QueryClientProvider } from "@tanstack/react-query";
import { render } from "@testing-library/react";
import type { ReactElement } from "react";
import { MemoryRouter } from "react-router";

export function renderRoute(element: ReactElement, initialEntry: string) {
  return render(
    <QueryClientProvider client={new QueryClient({
      defaultOptions: { queries: { retry: false }, mutations: { retry: false } }
    })}
    >
      <MemoryRouter initialEntries={[initialEntry]}>
        {element}
      </MemoryRouter>
    </QueryClientProvider>
  );
}
