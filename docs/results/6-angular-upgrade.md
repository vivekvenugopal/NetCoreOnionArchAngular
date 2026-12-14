# Issue 6: Upgrade the front-end application to angular latest version

## Overall result

**Status: done, with one disclosed limitation.** `UI/DemoUI` was upgraded from Angular 7.2 to Angular 21.2, one major version at a time via `ng update`, with the required supporting changes (ESLint tooling, removed abandoned/dead dependencies, HTTP interceptor re-wiring). Angular 22 (the true npm "latest" at the time of this work) could not be reached in this environment — see below.

Acceptance criteria from the plan:
- `@angular/core` and related `@angular/*` packages report the latest stable version — **partially met**. Reached v21.2.27, not v22.3.3. `@angular/cli@22`'s binary hard-exits (`process.exit(3)`) unless Node is `>=22.22.3`; the installed Node is `v22.22.0`. Upgrading the machine's global Node install is outside `UI/DemoUI/`'s scope and affects more than this repo, so it was not done. A `git stash` on the branch (`WIP: v22 update attempt - blocked by Node v22.22.0 < required v22.22.3`) holds the partial, unverified v22 attempt for whoever upgrades Node later.
- `npm install` succeeds with no `@angular/*` peer-dependency conflicts — **met**. (This required an extra fix mid-stream: the ESLint tooling was initially left pinned at v12-era versions, which broke this criterion; it was bumped to match Angular 21 instead of keeping the deviation.)
- `npm run build` succeeds — **met**, verified directly, production configuration (minified, no source maps).
- `npm test -- --watch=false` runs cleanly — **met**, and improved on "starts and exits cleanly": the project now has 2 real passing specs (previously 0), added specifically to cover a regression found during review (see Steps).
- App pages/behaviour unchanged — **not independently verified with a running backend**; verified via code review and the build/test suite, not a manual click-through against a live API.
- No unrelated package upgrades — **met**. `bootstrap`, `jquery`, `core-js` are byte-for-byte unchanged. `hammerjs` was removed, but that was Angular's own official v9 migration schematic (makes HammerJS opt-in, confirmed unused in this app), not a manual choice.

What was not verified: manual smoke-test of the running app against a live backend (login, Employee/User CRUD, the stepper/MatPaginator component) — build and automated tests pass, but no one clicked through the UI in a browser against the real API during this work.

What's needed before a release: reaching Angular 22 once the environment's Node version is upgraded (see Found along the way); a manual smoke-test against a running backend is recommended before any production deploy, since 14 major versions of framework internals changed.

## Steps

**1. `planner` — 2026-12-14 — done.** Produced the upgrade plan: sequential `ng update` path v7→v22, compatibility matrix, required code touch-points (`@ViewChild` static flags, `entryComponents`, styles.css tilde import), and recorded decisions for four open questions (single branch with per-version commits; no standalone/control-flow migration; remove flex-layout/protractor as unavoidable; proceed past Node engine warnings). Saved as `docs/plans/6-angular-upgrade.md`.

**2. `ui-developer` — 2026-12-13/14, multiple runs — done (v7→v21).** Executed the plan: one commit per major version (v8 through v21, 14 commits), each passing build+test before moving on. Along the way:
   - Fixed `@ViewChild` static flags at v8, verified Ivy/`entryComponents` removal at v9, migrated `tslint`→`@angular-eslint` at v12, removed `@angular/flex-layout` and `protractor`/e2e scaffolding (abandoned upstream / unused) in the v13-15 window, migrated to the esbuild `application` builder and fixed the `styles.css` tilde import at v17-18, declined the optional standalone/control-flow migration offered at v19-21 per the plan.
   - **Problem found and corrected mid-run:** an early attempt to work around a Node 17+/OpenSSL3 incompatibility with old webpack involved hand-patching a file inside `node_modules`. This was caught and reverted before being committed; the proper fix (`cross-env NODE_OPTIONS=--openssl-legacy-provider` in `package.json` scripts, later removed once the esbuild builder made it unnecessary) was used instead.
   - Stopped at v21: `@angular/cli@22` refuses to run on Node `v22.22.0` (needs `>=22.22.3`). Partial v22 work kept in a `git stash`, not merged.

**3. `code-reviewer` + `security-reviewer` — 2026-12-13/14 — done, findings sent back.** First full review round found:
   - **High severity, confirmed by code inspection:** the v18 commit removed `HttpClientModule` without replacing it with `provideHttpClient(withInterceptorsFromDi())`. Angular 21's `HttpClient` is tree-shakable by default (so requests still went out, masking the bug), but the legacy `HTTP_INTERCEPTORS` DI token used by this app's `JwtInterceptor`/`ErrorInterceptor` was never bridged into the new functional-interceptor chain — both interceptors were silently not running.
   - **Medium severity:** `angular.json`'s build target had `defaultConfiguration: ""`, so the documented `npm run build` command produced an unminified, source-mapped, non-production bundle instead of the expected production build.
   - **Medium severity, real supply-chain risk:** three ESLint plugin devDependencies were pinned to the floating `"latest"` dist-tag, and the ESLint toolchain was 9 majors behind Angular, pulling in EOL packages.
   - Lower-severity/informational findings (pre-existing, not introduced by this upgrade) were reported privately to the user rather than in this public document, per the guardrail against posting security-weakness details publicly.

**4. `ui-developer` — 2026-12-14 — done.** Fixed the high-severity interceptor bug: added `provideHttpClient(withInterceptorsFromDi())` to `app.module.ts`, and added a failing-then-passing regression test per the project's "write the failing test first" testing convention.

**5. `ui-developer` — 2026-12-14 — done.** Fixed the build-configuration and floating-version findings: set `defaultConfiguration: "production"`; pinned the three ESLint plugins to specific compatible versions; removed a stale `e2e/tsconfig.json` reference left over from the earlier e2e removal.

**6. `ui-developer` — 2026-12-14 — done, with one follow-up correction.** While verifying the previous fix, a bare `npm install` was found to still fail (ERESOLVE) because the ESLint tooling's `12.7.0` pin declared a peer dependency on `@angular/cli <13`, conflicting with the installed `@angular/cli@21`. Rather than accept this as a documented deviation, `@angular-eslint`/`eslint`/`@typescript-eslint` were bumped to versions matching Angular 21 (`21.3.1`/`^9.39.5`/`^8.75.0`), `.eslintrc.json` was regenerated via the official `ng g @angular-eslint/schematics:add-eslint-to-project` schematic, and the now-unneeded `ajv-keywords` override was removed. Verified: bare `npm install` succeeds; build, test and lint (runs to completion, no longer crashes on a missing rule — pre-existing app-code lint findings are unchanged in scope, fixing those was never an acceptance criterion) all checked directly.

**7. `code-reviewer` — 2026-12-14 — done, one finding sent back.** Second, narrower review round scoped to just the four fix commits above, found:
   - **Should-fix, confirmed empirically:** the regression test added in step 4 built its own isolated `TestBed` with the fix inlined, so it did not actually exercise `app.module.ts`'s real wiring — the reviewer proved this by reverting the real fix in a disposable worktree and showing the test still passed.
   - **Minor:** the plan doc's decision log overstated that lint was "verified green," when it actually runs to completion with pre-existing errors (not a regression, but an inaccurate claim).

**8. `ui-developer` — 2026-12-14 — done.** Added a genuine regression test that imports the real `AppModule` directly (rather than reconstructing its providers inline), confirmed it fails when the real fix is removed from `app.module.ts` and passes when it's present. Also updated `UI/DemoUI/CLAUDE.md`'s stale "Angular 7.2 / TypeScript 3.2 / RxJS 6.3" version line to the new versions.

**9. Main session — 2026-12-14 — done.** Corrected the plan doc's lint claim (step 7's minor finding).

## Found along the way

- **Angular 22 (true npm latest) could not be reached in this environment** because `@angular/cli@22` requires Node `>=22.22.3` and the installed Node is `v22.22.0`. This is a machine-level constraint outside `UI/DemoUI/`'s scope; upgrading it was not attempted without the owner's say-so. A partial, unverified v22 attempt is preserved in a `git stash` on the branch for whoever upgrades Node later.
- A pre-existing issue in `Server/` was found while tracing the HTTP interceptor bug's blast radius. Reported privately to the user, not detailed here, per the guardrail against posting security-weakness details in public project files.
- A pre-existing question about whether `HttpClient`'s DI wiring in this app ever fully worked as intended, independent of this upgrade, surfaced during review but was resolved as moot once the `app.module.ts` fix was applied and verified working end-to-end against the real module.
