# UI

Angular 21 with Angular Material, TypeScript 5.9 and RxJS 6.6.

## Commands
Run from `UI/DemoUI`.
- Install: `npm install`
- Build: `npm run build`
- Test: `npm test -- --watch=false`. Without that flag the command never ends.
- Run: `npm start`, then open http://localhost:4200. It expects the API at http://localhost:5000.

Import with the path aliases: `@model`, `@service`, `@shared` and `@constants`.

## Where code goes
All paths are under `UI/DemoUI/src/app`.

| Code | Location |
|---|---|
| Pages | `Pages/<Feature>`, declared in that feature's module |
| API calls | `Service` |
| Models matching the API | `model` |
| Validators and their messages | `Shared/Validators` |
| Reusable controls and dialogs | `Shared/Controls`, `Shared/PopupDialogs` |
| Route guards | `Shared/gaurds` (existing spelling) |
| Angular Material imports | `Shared/angular-material.module.ts` |

- Follow the patterns of the nearest existing page, and use Angular Material.
- Call the API through services, never directly from components.
- Take the API address from `environment`. Do not hardcode it.
- The interceptors already attach the token and handle errors. Do not repeat that in components.
- Unsubscribe from long-lived subscriptions.
- Hiding a button is not security. If an action needs a permission, the API must check it; report it if it does not.

## Styling
- Use Angular Material components first, then the Bootstrap classes already in use, such as `row`. Write custom CSS only for what they do not cover.
- Reuse the shared classes in `src/styles.css` before adding new ones: `btnSubmit`, `btnClear`, `matFormInput`, `matCardHeading`, `mainTable` and `mainToolBar`.
- Put styles for one component in its own `.component.css`. Add to `src/styles.css` only what several pages share.
- If the issue has an image of the wanted design, match its colours and look. Otherwise use the existing colours: `#337ab7` for toolbars, headings and main buttons, `lightgrey` for borders and secondary buttons, and the Material theme colours through `color="primary"`. Do not add near-matches of these.
- Keep the Roboto font and use `mat-icon` for icons.
- Do not use inline `style` attributes, `::ng-deep` or new `!important` rules, even though some older code does.
- Change how Material components look through their CSS variables, such as `--mat-form-field-outlined-outline-color`, set on a class in the component's CSS.
- Do not set fixed pixel widths for page layout, so that pages still fit smaller screens. Use `max-width` instead.
- Give icon-only buttons an `aria-label`, images an `alt` text and form fields a label.

## Comparing with a design
Tests do not show how a page looks, so render it and look at it.
1. Start `npm start` in the background, unless http://localhost:4200 already serves this folder. Stop it afterwards only if you started it.
2. Take a screenshot with headless Chrome or Edge, at the same proportions as the design image and again at phone width:
   `"<chrome or msedge>" --headless=new --disable-gpu --user-data-dir=<temp folder> --window-size=1440,860 --virtual-time-budget=10000 --screenshot=<temp folder>/page.png http://localhost:4200/<route>`
3. Open the design and the screenshot with `Read`, and compare them part by part.

Headless Chrome does not go narrower than about 500 pixels. Pages behind the login need the API running; if it is not, say the page was not compared.

## Tests
- Use Jasmine, in `.spec.ts` files next to the code.
- Cover validators, services, guards and form logic, including errors. Use `HttpClientTestingModule` for services.
- Do not test styling or Angular Material itself.
- For a bug fix, write the failing test first and watch it fail.
