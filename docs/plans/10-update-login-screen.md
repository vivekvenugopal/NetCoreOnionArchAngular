# Issue 10: Update Login Screen

## Requirement
Restyle the existing login screen to a two-panel layout, matching the issue's description (no linked design file, only a screenshot referenced in the issue text):
- Left panel: dark blue background, "Demo Application" name, a short welcome line.
- Right panel: white form card containing the existing "User Name" and "Password" fields, each with a label above the input, placeholder text inside, and an icon inside the input box; fields get a blue outline on focus.
- Buttons: "Login" as the primary filled blue button, "Clear" as an outlined/lighter button beside it.
- Responsive: panels stack vertically on phone-width screens.

Acceptance criteria:
- Login page visually shows the two-panel split described above, built with the existing Angular Material components already available in `AngularMaterialsModule` (`MatCardModule`, `MatFormFieldModule`, `MatIconModule`, `MatInputModule`, `MatButtonModule`).
- Username/password fields keep their current validation ("Username is required" / "Password is required") and their current `formControlName` bindings.
- Login and Clear buttons keep calling the existing `onSubmit()` and `clear()` methods with no behaviour change.
- At a mobile breakpoint (e.g. max-width 600px) the two panels stack instead of sitting side by side.
- None of the "placeholder" extras (show/hide password, Remember me, Forgot password link, Contact your administrator line) are implemented.

## UI changes
Files touched, all under `UI/DemoUI/src/app/Pages/Login/login-page/`:
- `login-page.component.html` — restructure markup into two panels:
  - `.leftPanel` div: app name ("Demo Application") and a short welcome line (static text, no new binding).
  - `.rightPanel` div: a `mat-card` holding the existing `<form [formGroup]="loginForm">`, with:
    - A label above each `mat-form-field` for "User Name" and "Password" (not Material's floating label, so placeholder example text can still sit inside the box).
    - `matPrefix` icons stay inside the `mat-form-field` box (already done for `person`/`lock`; confirm positioning after restyle).
    - Keep the password input `type="password"` (no visibility toggle — see Decisions).
    - Keep the existing `[ngClass]="{ 'is-invalid': submitted && f.username.errors }"` and error `*ngIf` blocks verbatim.
    - Keep the two buttons' `(click)="onSubmit()"` / `(click)="clear()"` bindings and `[disabled]="loading"` on Login; restyle classes only (`mat-raised-button color="primary"` for Login, `mat-stroked-button` for Clear).
    - Keep the `*ngIf="loginError"` error message div.
- `login-page.component.css` — replace the current fixed 600x400px two-`float`-div layout with:
  - A flex (or CSS grid) container splitting left/dark-blue panel and right/white-card panel.
  - Left panel background colour reusing the existing header blue `#337ab7` (already used for `.mainToolBar`, `.btnSubmit`, `.matCardHeading` in `UI/DemoUI/src/styles.css`), white text.
  - Input focus outline in the same blue, via a simple `:focus-within` box-shadow on `mat-form-field` rather than `::ng-deep` Material internals.
  - A `@media (max-width: 599px)` rule that stacks the two panels (`flex-direction: column`), full width each.
- `login-page.component.ts` — no changes. `onSubmit()`, `clear()`, `ngOnInit()`, validators and the `AuthenticationService` calls stay exactly as they are.
- `login-layout.component.html`/`.css` — left untouched; separate layout component, not mentioned by the issue.

No changes to `authentication.service.ts`, `model/User.ts`, routing, or any `Server/` file — this is template/CSS only.

## Explicitly out of scope (and why)
Per the issue's own words ("They're placeholders, so delete any your app doesn't support") and the root `CLAUDE.md` guardrail against adding unrequested features:
- **Show/hide password toggle** — not built. New interactive feature the issue flags as optional; skipping keeps the change minimal.
- **"Remember me" checkbox** — not built. The API has no refresh-token/remember-me endpoint (`Server/` auth only exposes `authenticate` and `Register`). A checkbox with no backing behaviour would be dead UI.
- **"Forgot password?" link** — not built. No password-reset endpoint exists in `Server/`.
- **"Contact your administrator" line** — not built. No admin-contact feature or static contact info exists elsewhere in the app.
- **Logo swap for the "D" placeholder** — not built. No logo was supplied; left panel keeps a plain text app name.

## Tests
Per `UI/DemoUI/CLAUDE.md`, styling/Material rendering itself is not tested. `login-page.component.spec.ts` does not currently exist; add it to cover the logic that must remain unchanged after the restyle:
- `onSubmit()` with an invalid form does not call `AuthenticationService.login` and leaves `submitted = true`.
- `onSubmit()` with a valid form calls `AuthenticationService.login` with username and base64-encoded password, navigates to `returnUrl` on success.
- `onSubmit()` failure path sets `loginError` from `error.Message` and resets `loading`.
- `clear()` resets `loginError` and the form group.

## Security
No change to login, permissions, secrets or personal data: the authentication call, token storage and error handling in `AuthenticationService` are untouched, no new endpoints or fields added, no new Material module needed. Security-reviewer is not needed for this issue.

## Decisions
- **Left-panel colour**: reuse `#337ab7` (existing header blue). Reason: issue says "a blue close to your current header colour" — this is that colour, already in the codebase.
- **Mobile breakpoint**: `max-width: 599px`, matching Angular Material's own `XSmall` breakpoint convention. Reason: issue says "phone-width screen" without a number; standard, reversible choice.
- **Labels above fields**: plain text label above each `mat-form-field` (not Material's floating label) so placeholder example text can stay inside the box. Reason: avoids conflict between floating label and "light example text inside."
- **Placeholder extras and logo**: left out entirely, per the issue's own instruction and the guardrail against unrequested features/screens.
