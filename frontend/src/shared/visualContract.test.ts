import { readFileSync } from "node:fs";
import { resolve } from "node:path";
import { describe, expect, it } from "vitest";

const frontendRoot = process.cwd();
const indexHtml = readFileSync(resolve(frontendRoot, "index.html"), "utf8");
const styles = readFileSync(resolve(frontendRoot, "src/styles.css"), "utf8");

describe("Vitreum visual theme contract", () => {
  it("activates HeroUI dark theme at the document root", () => {
    expect(indexHtml).toContain('class="dark"');
    expect(indexHtml).toContain('data-theme="dark"');
  });

  it("keeps visible shared surface and field boundaries", () => {
    expect(styles).toContain(".vitreum-card");
    expect(styles).toContain(".vitreum-inset");
    expect(styles).toContain(".vitreum-field");
    expect(styles).toContain("border: 1px solid rgb(255 255 255 / 20%)");
  });
});
