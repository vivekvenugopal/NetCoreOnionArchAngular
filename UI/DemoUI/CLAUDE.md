# UI

Angular 7.2 with Angular Material, TypeScript 3.2 and RxJS 6.3.

## Commands
Run from `UI/DemoUI`.
- Install: `npm install`
- Build: `npm run build`
- Test: `npm test -- --watch=false`. Without that flag the command never ends.
- Run: `npm start`, then open http://localhost:4200. It expects the API at http://localhost:5000.

Angular 7 predates current Node versions, so the build may fail on recent ones.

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

## Tests
- Use Jasmine, in `.spec.ts` files next to the code.
- Cover validators, services, guards and form logic, including errors. Use `HttpClientTestingModule` for services.
- Do not test styling or Angular Material itself.
- For a bug fix, write the failing test first and watch it fail.
