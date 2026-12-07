# Logging and archiving

## My Library

Open a movie, TV show, book or game from search and tap **+** beside its title to save it. The icon switches to **−**. Tap it to remove the item from your library.

On the **My Library** tab, swipe the covers in a category and tap one to open its detail page. Tap the category heading to open the full list. Use the refresh icon beside **My Library** to reload the previews. Previews show the most recently saved items first. Full lists also default to **Recently Saved** and can be sorted by **Oldest Saved** or **Title A–Z**. Changing the sort reloads the list from page one.

Saved items come from the signed-in user's records in `USER_MEDIA_LOGS`. Each preview includes the stored cover URL when available. Saving an existing item can fill in a missing cover when its provider has one.

## API

Use `movie`, `tv`, `book` or `game` for `{type}`. The item ID is the provider's `externalId` returned by search and the library.

### Library

- `GET /api/me/library/previews` returns up to 12 saved items in each of the `movie`, `tv`, `book` or `game` arrays.
- `GET /api/me/library` returns counts by media type.
- `GET /api/me/library/{type}?page=1&sort=recently-saved` returns `items`, `page`, and `hasMore` with up to 50 items per page. Each item uses the search result shape, including `externalId` and `posterUrl`. The optional `sort` accepts `recently-saved` (default), `oldest-saved`, or `title-asc`. Unsupported values return `400 Bad Request`.
- `GET /api/me/library/{type}/{externalId}` returns `{ "saved": true }` or `{ "saved": false }`.
- `GET /api/lookup/{type}/{externalId}?includeLibrary=true` includes the current user’s saved state with the media details.
- On the same item route, `PUT` saves the item and `DELETE` removes it from the library. Both return whether the item is saved. Repeating either request is safe.
- Library list items include the current user's `review` when one exists.

### Reviews

- `GET /api/me/reviews/{type}/{externalId}` returns the review as `{ "rating": 1-5, "body"?: string }`, or `204 No Content` when none exists.
- `POST /api/me/reviews/{type}/{externalId}` creates or replaces the review and returns it. `rating` is required (`1`–`5`); `body` is optional.
- `DELETE /api/me/reviews/{type}/{externalId}` removes the review and returns `200 OK` with an empty body.

- Note: Creating a review requires the media item to be in the user's library; otherwise `POST` returns `404`. An existing review can still be updated after the title is removed from the library.

## Authentication

The frontend sends a Clerk bearer token using the shared `fetchWithAuth` helper.
The backend resolves the verified Clerk identity to a Palette user and scopes library operations to that user.
Missing authentication returns 401. A missing profile after shared provisioning returns 404.

## Verification

Use the normal local setup with Clerk and the provider credentials. Save an item from search, open it from its library list, rate and review it, then remove it and return to the list.

Run from frontend/: npx tsc --noEmit and npx expo lint --no-cache.
Run from the repository root: node --test tests/frontend/my-library.test.cjs.
For backend tests, run dotnet test tests/Palette.Tests.csproj (the same project used by CI).
The existing PostgreSQL fixture starts an isolated container, or accepts the documented
PALETTE_TEST_DB_CONNECTION override for a local palette_integration_test database.
Library integration tests cover account isolation, repeated saves and removals, category previews,
cover backfills, and the saved state returned with media details.
Authentication tests use the shared test-only identity handler while keeping production
authorization and profile provisioning enabled. Real Clerk sign-in still needs device testing.
