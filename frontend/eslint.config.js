import js from "@eslint/js";
import boundaries from "eslint-plugin-boundaries";
import reactHooks from "eslint-plugin-react-hooks";
import globals from "globals";
import tseslint from "typescript-eslint";

export default tseslint.config(
  {
    ignores: ["dist/**", "src/api/generated/**"]
  },
  js.configs.recommended,
  ...tseslint.configs.strict,
  reactHooks.configs.flat.recommended,
  {
    files: ["public/**/*.js"],
    languageOptions: {
      globals: globals.browser
    }
  },
  {
    files: ["src/**/*.{ts,tsx}"],
    languageOptions: {
      globals: globals.browser
    },
    plugins: {
      boundaries
    },
    settings: {
      "boundaries/elements": [
        { type: "app", pattern: "src/app/*" },
        { type: "api", pattern: "src/api/*" },
        { type: "feature", pattern: "src/features/*" },
        { type: "shared", pattern: "src/shared/*" }
      ]
    },
    rules: {
      "boundaries/dependencies": [
        "error",
        {
          default: "disallow",
          policies: [
            {
              from: { element: { type: "app" } },
              allow: { to: { element: { types: ["api", "feature", "shared"] } } }
            },
            {
              from: { element: { type: "feature" } },
              allow: { to: { element: { types: ["api", "shared"] } } }
            },
            {
              from: { element: { type: "api" } },
              allow: { to: { element: { type: "shared" } } }
            }
          ]
        }
      ],
      "no-restricted-globals": [
        "error",
        {
          name: "fetch",
          message: "Use the single API client in src/api/client instead of raw fetch."
        }
      ],
      "no-restricted-imports": [
        "error",
        {
          paths: [
            {
              name: "openapi-fetch",
              message: "Only src/api/client may import openapi-fetch."
            },
            {
              name: "@heroui/react",
              importNames: ["Card"],
              message: "Use SurfaceCard from src/shared/SurfaceCard so Vitreum theme and boundary contrast stay consistent."
            }
          ]
        }
      ]
    }
  },
  {
    files: ["src/api/client.ts", "src/shared/SurfaceCard.tsx"],
    rules: {
      "no-restricted-globals": "off",
      "no-restricted-imports": "off"
    }
  }
);
