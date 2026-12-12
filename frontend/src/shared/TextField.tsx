import { forwardRef, type InputHTMLAttributes } from "react";

export const TextField = forwardRef<HTMLInputElement, InputHTMLAttributes<HTMLInputElement>>(
  function TextField({ className, ...props }, ref) {
    return (
      <input
        ref={ref}
        {...props}
        className={["vitreum-field", className].filter(Boolean).join(" ")}
      />
    );
  }
);
