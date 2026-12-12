# Server-only credentials

Credential files remain at their existing server paths in this directory and in
Developer Vault where already configured. They are local runtime inputs, never
Git source. Do not commit credentials, encrypted credential bundles, OAuth client
files, tokens or keys. `.gitignore` excludes their contents.

Models and services keep using the same paths; no new credential repository or
credential service is required. Existing Developer-managed credential access
continues unchanged. Provision credentials separately when setting up a server.

The owner explicitly elected to retain historical test-credential commits when
making this repository public. Earlier credential values therefore remain public.
New credentials must stay server-only and must never reuse publicly exposed values.
