import { ActionButton } from "./ActionButton";

type Props = {
  title: string;
  refreshLabel: string;
  refreshing: boolean;
  onRefresh: () => void;
};

export function PageHeader({ title, refreshLabel, refreshing, onRefresh }: Props) {
  return (
    <header className="flex items-center justify-between gap-4">
      <div>
        <p className="text-sm font-semibold tracking-[0.18em] text-accent">VITREUM</p>
        <h1 className="mt-2 text-3xl font-semibold tracking-tight">{title}</h1>
      </div>
      <ActionButton disabled={refreshing} onClick={onRefresh} quiet>
        {refreshLabel}
      </ActionButton>
    </header>
  );
}
