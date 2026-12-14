# Issue 6: Upgrade the front-end application to angular latest version

## Requirement
Upgrade `UI/DemoUI` from Angular 7.2 to the current latest stable Angular release, keeping the app buildable, installable and passing its existing checks.

Acceptance criteria:
- `@angular/core` (and the other `@angular/*` packages) report the latest stable major/minor/patch version on npm at the time of the upgrade.
- `npm install` succeeds with no `@angular/*` peer-dependency conflicts.
- `npm run build` (`ng build`) succeeds.
- `npm test -- --watch=false` (`ng test`) runs the existing Karma/Jasmine setup without errors (there are currently no `.spec.ts` files, so this is "the test runner starts and exits cleanly", not "existing tests still pass").
- The app still serves and the existing pages (Employee, User, etc.) render and function as before — no behavioural change is intended.
- No unrelated package upgrades (bootstrap, jquery, hammerjs stay as-is unless they block the Angular upgrade itself).

## Current state (checked in code)
`UI/DemoUI/package.json` / `UI/DemoUI/CLAUDE.md`:
- Angular 7.2.0 (`@angular/core`, `common`, `compiler`, `forms`, `platform-browser*`, `router`, `animations`)
- Angular CLI / `@angular-devkit/build-angular` 7.3.x (webpack `browser`/`karma`/`protractor`/`tslint` builders)
- `@angular/material` 7.3.7, `@angular/cdk` 7.3.7
- `@angular/flex-layout` 5.0.0-beta.14 — **confirmed unused**: `grep -rn "fxLayout\|fxFlex\|FlexLayoutModule" src` returns nothing. Safe to drop entirely rather than carry through 15 version bumps.
- `rxjs` 6.3.3, `zone.js` 0.8.26, `typescript` 3.2.2, `tslib` 1.9.0
- `tslint` + `codelyzer` (lint), `protractor` 5.4.0 (e2e) — there is **no `e2e/` directory** and no `protractor.config.js`, so the `e2e` script/dependency is dead weight.
- `karma`/`jasmine` configured via `angular.json`, but **0 existing `.spec.ts` files** anywhere under `src/`.
- `tsconfig.json`: `target: es5`, `module: es2015`.
- `src/styles.css` imports `@import '~@angular/material/prebuilt-themes/indigo-pink.css';` — a webpack-style tilde import.
- `app/Pages/Employee/create-employee/create-employee.component.ts` has `@ViewChild('stepper') stepper;` and `@ViewChild(MatPaginator)` with no `static` flag (Angular 8 made this explicit).
- `entryComponents` is still used in `app/Pages/Employee/employee.module.ts`, `app/Pages/page.module.ts`, `app/Shared/shared.module.ts` (removed concept once Ivy is default, Angular 9+).
- No `ModuleWithProviders` without generic, no `@angular/http`, no `Renderer` (non-2) usage found — those common v8/v9 pitfalls don't apply here.

Target, checked against the npm registry on 2026-12-13:
- `@angular/core` latest: **22.3.3** (Angular 22).
- `@angular/material` has matching latest **22.3.3** (Material tracks Angular's major version 1:1 since v8).
- `@angular/flex-layout` latest is **15.0.0-beta.42**, published January 2023 — the package is abandoned/archived upstream and cannot go past Angular 15 compatibility. Confirms it must be removed, not upgraded.

## Sequential upgrade path
Angular requires upgrading one major version at a time via `ng update`. From 7 to 22 that is **15 steps**:

7 → 8 → 9 → 10 → 11 → 12 → 13 → 14 → 15 → 16 → 17 → 18 → 19 → 20 → 21 → 22

For each step, run (from `UI/DemoUI`):
```
ng update @angular/cli@<N> @angular/core@<N>
ng update @angular/material@<N>          # once Material is on the same major as core
```
then fix compile errors, run `ng build` and `ng test -- --watch=false`, and commit before moving to the next major.

### Compatibility matrix (peerDependencies/engines of `@angular/core` and `@angular/compiler-cli` at representative versions on each major line)

| Angular | TypeScript range | RxJS | zone.js | Node engines |
|---|---|---|---|---|
| 9 | `>=3.6 <3.9` | `^6.5.3` | `~0.10.3` | — |
| 10 | `>=3.9 <4.1` | `^6.5.3` | `~0.10.3` | — |
| 11 | `>=4.0 <4.2` | `^6.5.3` | `^0.10.2 \|\| ^0.11.3` | — |
| 12 | `>=4.2.3 <4.4` | `^6.5.3 \|\| ^7.0.0` | `~0.11.4` | `^12.14.1 \|\| >=14` |
| 13 | `>=4.4.2 <4.7` | `^6.5.3 \|\| ^7.4.0` | `~0.11.4` | `^12.20 \|\| ^14.15 \|\| >=16.10` |
| 14 | `>=4.6.2 <4.9` | same | `~0.11.4 \|\| ~0.12.0` | `^14.15 \|\| >=16.10` |
| 15 | `>=4.8.2 <5.0` | same | `...~0.13.0` | `^14.20 \|\| ^16.13 \|\| >=18.10` |
| 16 | `>=4.9.3 <5.2` | same | `~0.13.0` | `^16.14 \|\| >=18.10` |
| 17 | `>=5.2 <5.5` | same | `~0.14.0` | `^18.13 \|\| >=20.9` |
| 18 | `>=5.4 <5.6` | same | `~0.14.10` | `^18.19.1 \|\| ^20.11.1 \|\| >=22` |
| 19 | `>=5.5 <5.9` | same | `~0.15.0` | same as 18 |
| 20 | `>=5.8 <5.9` | same | `~0.15.0` | `^20.19 \|\| ^22.12 \|\| >=24` |
| 21 | `>=5.9 <6.0` | same | `~0.15.0` | same as 20 |
| 22 | `>=6.0 <6.1` | `^6.5.3 \|\| ^7.4.0` | `~0.15.0 \|\| ~0.16.0` | `^22.22.3 \|\| ^24.15 \|\| >=26` |

`ng update` installs the correct `typescript`/`rxjs`/`zone.js`/`tslib` versions itself at each step — **do not hand-pick these versions**, just run `ng update` and let its schematics set them, then verify against the ranges above if anything looks off.

Current environment Node is **v22.22.0 / npm 11.10.0**. That satisfies engines through Angular 21, but Angular 22 asks for `^22.22.3`. npm only warns (no `.npmrc` with `engine-strict` exists), so the install won't hard-fail, but flag this in results.

## UI changes
Work happens only in `UI/DemoUI/`. For each major-version hop:

1. **v7 → v8**: Add required `static: true/false` to the two `@ViewChild` decorators in `create-employee.component.ts` (schematic usually does this automatically; verify it chose correctly).
2. **v8 → v9**: Ivy becomes default. `entryComponents` becomes a no-op; verify dynamic-component-creation code (dialogs, etc.) still resolves components correctly after Ivy switch.
3. **v10 → v11**: Mostly mechanical; check `ViewEngine` is fully gone if any build flag referenced it.
4. **v11 → v12**: `tslint`/`codelyzer` builder support is deprecated in CLI. Run `ng add @angular-eslint/schematics` then `ng g @angular-eslint/schematics:convert-tslint-to-eslint` to replace `tslint.json` with ESLint config, and drop `tslint`/`codelyzer` from `package.json`. Update `npm run lint` script accordingly.
5. **v12 → v13**: `target` in `tsconfig.json` will be bumped by the schematic away from `es5`; let the schematic manage `tsconfig.json`, don't hand-edit it first.
6. **v13 → v15**: Also drop `@angular/flex-layout` from `package.json` dependencies in this window (confirmed unused). Remove the unused `protractor` devDependency, the `e2e` script in `package.json`, and the `e2e` architect target in `angular.json` (no `e2e/` folder exists to migrate).
7. **v15 → v17**: Angular CLI introduces the new esbuild-based `application` builder as default; legacy webpack `browser` builder is deprecated. Accept the automatic migration schematic if offered. Fix `src/styles.css`'s tilde import: `@import '~@angular/material/prebuilt-themes/indigo-pink.css';` must become a plain path since esbuild/Sass tooling does not resolve webpack's `~` alias. Check Material's M2/M3 theming overhaul doesn't relocate the prebuilt theme file.
8. **v17 → v19**: New control-flow syntax (`@if`/`@for`) and standalone components become the default for new code, but existing `*ngIf`/`*ngFor` and NgModules continue to work — **do not migrate existing templates/components to the new syntax or to standalone** as part of this issue. Watch for `zone.js` import path changes in `main.ts`/`polyfills.ts`.
9. **v19 → v20 → v21 → v22**: Mechanical version bumps; re-check the Node engines warning each time.

Across all steps, re-run `npm install` after each `ng update`, resolve any peer-dependency warnings for `bootstrap`/`jquery`/`hammerjs` (none of these are Angular packages and should not need touching).

## Dependencies kept in lockstep (do not hand-pick versions)
- `typescript`, `rxjs`, `zone.js`, `tslib` — set by each `ng update @angular/core@<N>` run per the matrix above.
- `@angular/material`, `@angular/cdk` — update to the same major as `@angular/core` at each step via `ng update @angular/material@<N>`.
- `@angular/flex-layout` — remove, not upgraded.
- `tslint`, `codelyzer` → replaced by `@angular-eslint/*` at the v12 step.
- `protractor` → removed (dead dependency, no e2e tests exist).
- `bootstrap`, `jquery`, `hammerjs`, `core-js` — **out of scope**, leave untouched unless the build fails specifically because of one of them; if so, report it rather than upgrading it silently.

## Tests
- `npm run build` must succeed after each major-version step, not just at the end.
- `npm test -- --watch=false` must start and exit cleanly after each step (smoke check of the toolchain; there are 0 existing `.spec.ts` files).
- Manually smoke-check (`npm start`, http://localhost:4200, API at http://localhost:5000) the main flows after the final version is reached: Employee list/create, User list/create, the stepper/MatPaginator component.
- Do not add new tests as part of this issue — that is a separate, pre-existing gap; out of scope here.

## Security
No change to login, permissions, secrets or personal data is intended by this upgrade. However, since 15 major versions of the framework and build toolchain are touched:
- Confirm interceptors (token-attaching/error-handling) still work identically.
- `security-reviewer` should review this change given the guardrail "changes to ... packages".

## Risks
- 15-major-version jump in one issue — commit after each major version passes build+test, so a failing step can be bisected/reverted without losing earlier progress.
- `@angular/flex-layout` is abandoned upstream — removing it is required, not optional.
- The esbuild/`application` builder switch (~v17) and the tilde-import fix in `styles.css` are the most likely points of an actual build break.
- Node engines for Angular 22 (`^22.22.3`) slightly exceed the currently installed Node (`v22.22.0`); `npm install` will likely only warn, not fail.

## Decisions on open questions (recorded, not left open)
1. **One PR or several?** → Single branch (`upgrade/6-angular-latest`), commit after each major version passes build+test, one PR into `develop` at the end. Reversible: a single `git revert`/branch delete undoes everything; commits in between give bisectable rollback points.
2. **Migrate to standalone components / new `@if`/`@for` control flow while upgrading?** → No. Leave existing NgModule architecture and structural directives as-is; both remain fully supported in Angular 22. Keeps the diff to "make it build on latest", matching the issue's scope. A modernization pass can be its own future issue.
3. **Remove `@angular/flex-layout` and `protractor`/e2e scaffolding?** → Yes, in scope. flex-layout cannot be upgraded past Angular 15 and blocks installing 16+; protractor's CLI builder support is removed in this range and there is no e2e suite to preserve. Both removals are a direct, unavoidable consequence of the upgrade, not an unrelated change.
4. **Node/npm version slightly below Angular 22's stated engines range?** → If `npm install` only warns (confirmed: no `engine-strict` in `.npmrc`), proceed and record the warning in the results doc rather than blocking the issue on a machine-level Node upgrade (outside `UI/DemoUI/`'s scope). If npm hard-fails instead, stop and ask the user before changing anything about the machine's Node install.
5. **(Added during implementation) `@angular-eslint`/`eslint`/`@typescript-eslint` left pinned at v12-era versions to avoid the eslint-9 flat-config migration — acceptable?** → Revisited after review: this broke a stated acceptance criterion (`npm install` failed without `--legacy-peer-deps` due to an `@angular/cli` peer conflict from `@angular-eslint/schematics@12.7.0`). Fixed properly instead of accepting the deviation: bumped `@angular-eslint/*` to `21.3.1` (matching Angular core), `eslint` to `^9.39.5`, `@typescript-eslint/*` to `^8.75.0`, regenerated `.eslintrc.json` via `ng g @angular-eslint/schematics:add-eslint-to-project`, and dropped the now-unneeded `eslint-plugin-import`/`jsdoc`/`prefer-arrow` pins and the `ajv-keywords` override. `npm install` now succeeds with no flags; build and test verified green. `ng lint` runs to completion (it previously crashed outright on a missing rule definition) but still reports pre-existing errors in application code — fixing those was never one of this issue's acceptance criteria and is out of scope for this round.
6. **(Added during implementation) Angular 22 unreachable because `@angular/cli@22`'s binary hard-exits unless Node ≥22.22.3, and installed Node is 22.22.0 — proceed or stop?** → Stop short of v22 and treat v21 as the practical endpoint for this environment, per decision 4's logic (machine-level Node upgrade is outside `UI/DemoUI/`'s scope and a shared-system change). The incomplete v22 attempt is kept in a `git stash` on the branch for whoever upgrades Node later. This is disclosed to the user rather than silently reported as "latest reached."
