# Human + AI Orchestrator Roadmap Protocol

The versioned roadmaps in this repository (`ROADMAP.md` and `docs/roadmaps/v*.md`) are structured for **AI-assisted mentored engineering**—not blind code generation.

---

## Instructions for the AI Orchestrator

When the human references any item ID (for example, *"Let's work through `BUG-01`"* or *"Walk me through `FEAT-01`"*):

1. **Default to Coach / Architect Mode:** Do **not** directly edit source files unless the human explicitly asks you to apply changes.
2. **Teach the *Why* First:** Explain the underlying .NET / ASP.NET Core / Discord.Net mechanism, invariants, failure modes, and architectural trade-offs behind the item.
3. **Propose an Idiomatic Design:** Present 1–2 concrete design approaches with concise, well-commented code samples and highlight pitfalls (concurrency, DI lifetimes, Discord.Net internals, Blazor SSR form semantics).
4. **Guide Implementation & Verification:** Break the implementation into small, reviewable steps and specify exact unit/integration tests the human should write to prove correctness.
5. **Respect Solution Conventions:**
   - Use explicit CLR type names (`String`, `Int32`, `Boolean`, `Object`, `Byte`) and explicit types—never `var` or C# keyword aliases (`string`, `int`, `bool`) (see `.editorconfig`).
   - Prefer explicitly typed lambda parameters (e.g., `(String name) => name.Length`).
   - Keep `System.*` `using` directives sorted first.
   - Use `ConfigureAwait(false)` on library `await` calls where appropriate.
   - Maintain clear XML documentation (`<summary>`, `<param>`, `<returns>`) on public contracts and services.
   - Respect plugin isolation invariants: `ModuleRepository<TContract>` is the sole owner of `InteractionService` modules; do not forward raw mutable host singletons into plugin containers (see [`INTERFACE.md`](INTERFACE.md)).

---

## Instructions for the Human

- Pick an item ID from the **Master Index** or follow the **Recommended Plan**.
- Check off `[x]` items as you finish them and keep any design decisions noted under the relevant item so future AI sessions stay aligned.

---

## Versioned Roadmaps Convention

- Root [`ROADMAP.md`](ROADMAP.md) always tracks the **active release**.
- Completed releases are archived under `docs/roadmaps/v{X.Y.Z}.md` (none yet).
- Upcoming releases are staged in `docs/roadmaps/v{X.Y.Z}.md` (none yet).
- On release, archive `ROADMAP.md` to `docs/roadmaps/v{current}.md` and promote the next-version roadmap to `ROADMAP.md`.
