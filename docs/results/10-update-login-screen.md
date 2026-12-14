# Issue 10: Update Login Screen

## Overall result

**Status: second version done, waiting for the owner's review.** The first version (pull request #11, merged) did not match the design image in the issue. The owner reported it, and steps 4 to 6 correct it.

- Matches the design image: met. The main session compared a 1440x860 screenshot with the image, and checked that the panels stack at 500 pixels wide.
- Intended differences: "Remember me", "Forgot password?" and "Contact your administrator" are left out, because the app does not support them and the issue says to delete those. The font is still Roboto.
- Show/hide password is now included, because it works entirely in the browser. This replaces the decision in the plan, as do the colours, which now come from the image.
- Not verified: signing in against a running API, and phones narrower than 500 pixels.
- Before a release: sign in once against a running API.

### First version

Implementation and code review are complete; security review was not needed (no login/auth/endpoint/secret code was touched, confirmed by the diff).

Acceptance criteria from the plan:
- Two-panel layout (dark blue left panel, white form card right) — met, per ui-developer (visual check not independently performed by the main session; see below).
- Username/password fields keep current validation and bindings — met, verified by new unit tests (`login-page.component.spec.ts`) and build/test run.
- Login/Clear buttons keep current behaviour (`onSubmit()`/`clear()`) — met, verified by the same unit tests.
- Phone-width stacking (`max-width: 599px`) — implemented in CSS; not independently verified in a browser.
- No placeholder extras implemented (show/hide password, remember me, forgot password, contact admin) — met, confirmed none were added.

What was not verified: a manual/visual check of the two-panel layout and responsive stacking in a running browser — only `npm run build` and `npm test -- --watch=false` were run (both passing: build succeeds, `TOTAL: 7 SUCCESS`), by both `ui-developer` and `code-reviewer` independently.

What's needed before a release: a manual smoke-test of the login page in a browser at desktop and phone widths before deploy.

## Steps

**1. `planner` — 2026-12-14 — done.** Produced the implementation plan: two-panel restyle of the existing login component (template + CSS only, no `.ts`/service/API changes), explicitly excluding the issue's "placeholder" extras (show/hide password, remember me, forgot password link, contact-administrator line, logo) since the app has no backend support for them. Saved as `docs/plans/10-update-login-screen.md`.

**2. `ui-developer` — 2026-12-14 — done.** Restructured `login-page.component.html`/`.css` into a dark-blue left panel ("Demo Application" heading + welcome line) and a white `mat-card` right panel, keeping all existing form bindings, validation and button click handlers unchanged. Added `login-page.component.spec.ts` (did not previously exist) covering `onSubmit()` (valid/invalid/failure paths) and `clear()`. None of the out-of-scope placeholder extras were added. Verified by the agent: `npm run build` succeeds; `npm test -- --watch=false` reports `TOTAL: 7 SUCCESS` (5 new + 2 pre-existing specs). One minor deviation noted and disclosed: the old static "Login" heading inside the form card (plain text, no binding) was dropped as redundant with the new left-panel heading — not explicitly called for by the plan but has no behavioural effect.

**3. `code-reviewer` — 2026-12-14 — done, approved.** Reviewed the full diff against `develop`. Confirmed: `login-page.component.ts`, `authentication.service.ts` and `model/User.ts` are byte-for-byte untouched; all existing bindings, validation blocks and click handlers preserved verbatim; no excluded placeholder features present; no unrelated changes (nothing in `Server/`, `login-layout.*`, `package.json`); the 5 new spec tests are meaningful (set up real preconditions, assert real outcomes) and independently re-ran `npm run build` (succeeds) and `npm test -- --watch=false` (`TOTAL: 7 SUCCESS`). Two findings, neither a blocker:
   - Should-fix (informational only, no action needed): the dropped "Login" heading disclosed by `ui-developer` was verified to match the actual diff and is low-risk.
   - Minor: the new plain-text field labels have no `for`/`id` association with their inputs — a pre-existing accessibility gap (the old markup had no label at all), not a regression introduced by this change, and not required to fix for this issue.
   Security review was not run — correctly out of scope, since no login/auth/endpoint/secret/permission code was touched.

**4. Main session — 2026-12-15 — done.** Found the cause: the planner and ui-developer never opened the image, so the first version followed only the text, and nobody compared the page with the design. Rebuilt the login template and styles from the image, removed the toolbar from the login layout because the design has none, and loaded the bold weight of Roboto. Build passed and all 8 tests passed.

**5. `security-reviewer` — 2026-12-15 — done, passed.** One low finding: a revealed password stayed visible after Clear or a failed login. Fixed in step 6.

**6. `code-reviewer` — 2026-12-15 — done, approved.** Build and 8 tests passed when the reviewer ran them. Minor findings: "required" messages stayed after Clear, and no test covered those messages. The main session fixed both, along with the finding from step 5, and added two tests. Build passed and all 10 tests passed. These last fixes were not reviewed again. Not changed: the field borders and placeholder text follow the design, but their contrast is estimated to be below accessibility guidelines.

## Found along the way
- Pre-existing accessibility gap: the login form's input labels have no `for`/`id` association with their controls (see review finding above). Fixed in the second version.
