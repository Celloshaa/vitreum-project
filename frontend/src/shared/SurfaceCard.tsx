import { Card } from "@heroui/react";
import type { ComponentProps } from "react";

function SurfaceCardBase({ className, ...props }: ComponentProps<typeof Card>) {
  return (
    <Card
      {...props}
      className={["vitreum-card", className].filter(Boolean).join(" ")}
    />
  );
}

export const SurfaceCard = Object.assign(SurfaceCardBase, {
  Header: Card.Header,
  Content: Card.Content,
  Title: Card.Title,
  Description: Card.Description
});
