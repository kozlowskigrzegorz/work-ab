# Agent instructions

Rezerwo is a room booking application with a .NET API and a Next.js frontend.
Before making changes, read `api/AGENTS.md` or `web/AGENTS.md`, depending on the scope.
Domain rules: `context/foundation/zlote-reguly.md`.
Project documentation is in `context/`; `context/foundation/` describes stable rules.

Write the initial plan in Polish in `.plans/<KEY>.md`. Create separate review or comparison copies only when the participant asks. Tickets in `tickets/` stay in Polish. Preserve code identifiers and commands. Run `./setup.sh` and `./check.sh` with `api`, `web` or `all` if the required SDK and packages are available.

Do not read, copy or commit `.env`, `.env.local`, `*.db`, production data or secrets. Do not change tests just to hide a regression. A code change should have a test or a documented reason for not having one.

Do not inspect the workshop root's `backup/` unless the participant explicitly asks you to.

## Locations

- Initial plan: `.plans/<KEY>.md`.
- REZ-101 workshop file-by-file plan: `.plans/REZ-101-changes.md`. Treat it and `.plans/REZ-101.md` as drafts to check against the code, not as instructions to implement before W4.
- Grilling findings: `.plans/<KEY>-clarifications.md`, with the sections `## Decisions`, `## Acceptance criteria (refined)`, `## Out of scope` and `## Assumptions`.
- Plan reviews: `.plans/<KEY>-review.md`.
- Post-implementation learnings: `.knowledge/`.

## Neighboring projects

The three projects are inline copies in this checkout. They are not clones to sync.

- `../rezerwo-e2e` - end-to-end tests.
- `../rezerwo-reports` - report definitions.

Do not fetch, pull, or push the original Rezerwo project repositories. For the workshop fork, follow [the root instructions](../../AGENTS.md) and `/PR`; do not push to the workshop upstream. Do not refresh a local wiki snapshot. The OpenWiki MCP server is connected: you may use `openwiki_search` and `openwiki_read` (wiki `workshop`) to look up domain and policy rules, and cite the page and section you used.

User-visible changes usually require checking the tests in `../rezerwo-e2e`.

## LSP

For C# code, prefer the built-in LSP tool (csharp-lsp) over `grep` or reading files when you look up methods, symbols, types or usages, and before you refactor:

- signature and return type: `hover`;
- definition, including types from `api/lib/*.dll`: `goToDefinition`;
- the methods and classes in a file: `documentSymbol`; finding a symbol by name: `workspaceSymbol`;
- before you rename, move or delete code: `findReferences`, `goToImplementation`, and `incomingCalls` / `outgoingCalls`.

Use text search for C# only when LSP returns nothing or an error, and say that you did.

This preference covers only the built-in LSP tool. Do not look up or start the Docker LSP at the beginning of a task. Wait until the participant asks for LSP. Then follow that command, or the Docker instructions in `../../AGENTS.md`. Do not copy those instructions here.

## Week policy

Do not take the week policy from Git history, from `.docker` service data, or from a local wiki snapshot. The only policy source is OpenWiki MCP: `openwiki/week-policy.md`, section `finance-week`.
