# Sprint 3 — Final Project

Palette helps users discover movies, TV shows, books, and games and organize them in a personal library. Sprint 3 adds game discovery, ratings and reviews, personalized recommendations, and sharing to the search and archive workflows from [Sprint 2](sprint2.md).

## Try Palette

Follow the [Android installation instructions](../README.md#try-palette-on-android--testers) and download the APK from [GitHub Releases](https://github.com/ArionKennedy/PaletteProject/releases). Open the app online and create an account or sign in. The deployment is configured to use the [Render API](https://palette-api-1ceq.onrender.com/api/test).

Suggested evaluation path once the final build is verified:

1. Create an account, then search for a movie, TV show, book, or game and open a result.
2. Save media to My Library, open a full category list, and switch between **Recently Saved**, **Oldest Saved**, and **Title A–Z**.
3. Rate and review a saved media, then try sharing it from its detail screen.
4. Browse personalized movie, TV show, and book recommendations in **Explore**.

**Pending team verification:** Confirm the final APK or live app link and build version, check the above steps against that build, and record any evaluator account instructions. Share any needed credentials to graders.

## Changes since Sprint 2

| Area | Integrated change | Evidence |
| --- | --- | --- |
| Search | Added video game search and lookup through IGDB. | [PR #97](https://github.com/ArionKennedy/PaletteProject/pull/97) |
| Authentication | Added password guidance to sign-up and reset and made mobile authentication screens scrollable. | [PR #105](https://github.com/ArionKennedy/PaletteProject/pull/105), [PR #121](https://github.com/ArionKennedy/PaletteProject/pull/121) |
| My Library | Ordered saved items by timestamp and added sort choices to paginated category lists. | [PR #106](https://github.com/ArionKennedy/PaletteProject/pull/106), [PR #120](https://github.com/ArionKennedy/PaletteProject/pull/120) |
| Reviews and sharing | Added ratings and written reviews and enabled sharing saved media with the user's review when available. | [PR #111](https://github.com/ArionKennedy/PaletteProject/pull/111), [PR #119](https://github.com/ArionKennedy/PaletteProject/pull/119) |
| Explore | Added personalized movie, TV show, and book recommendations. | [PR #83](https://github.com/ArionKennedy/PaletteProject/pull/83) |

See the [project board](https://github.com/users/ArionKennedy/projects/4) for task tracking.

## Testing and regression evidence

- Backend unit tests cover business logic and provider behaviour. HTTP and PostgreSQL integration tests cover routing, authorization, persistence, and constraints. The frontend uses Node and Jest suites for selected authentication, library, and UI behaviour. The [CI workflow](../.github/workflows/ci.yml) runs frontend, backend, and machine learning test jobs on pull requests, pushes to `develop` and `master`, and manual dispatch.
- The December 5 local backend run recorded **973 passing tests**, **79.4% line coverage**, and **70.9% branch coverage**. The [sorting PR](https://github.com/ArionKennedy/PaletteProject/pull/120) also reports 80 passing frontend tests for its verification run. See the [coverage report](evidence/backend-test-coverage-12-05.png) and [testing guide](testing.md) for scope and reproduction steps.
- Sprint 3 adds regression coverage for library ordering and pagination, including titles saved on the same day. The [Sprint 2 gaps](sprint2.md#test-coverage-and-gaps) around real Clerk sessions, password-reset email, device layout, and deployed connectivity still need representative deployed checks. A full mapping from story acceptance criteria to tests or recorded manual checks is also pending.

**Pending final evidence:** Link the CI run and coverage artifacts for the final submission commit and record the deployed checks performed on the evaluator build.

## Load testing

**Pending team evidence.** Add the tool, test environment, script, and representative workload. Report actual concurrency, throughput, response times, errors, and a bottleneck or limitation. State whether the system sustained the course baseline of **20 concurrent users and 200 requests per minute**.

## Targeted performance investigation

**Pending team evidence.** Link one focused profiling or diagnostic investigation. Describe the operation examined, the tool or method used, what took time, and what the team changed or learned.

## Security and static analysis

**Pending team evidence.** Link the automated tool's pipeline configuration and results when available. Summarize the main findings and the fixes, mitigations, or justifications for any High or Critical findings.

## Docker, CI/CD, and deployment

- The [backend Dockerfile](../backend/Dockerfile) packages the ASP.NET Core API. The [backend deployment workflow](../.github/workflows/deploy_backend.yml) builds a `linux/amd64` image, publishes `latest` and commit-SHA tags for `palette-api` on Docker Hub, and calls the Render deploy hook. **Pending team confirmation:** Add the published Docker Hub URL and the successful run for the final image.
- Render holds backend runtime settings, including the Supabase connection string and provider credentials. GitHub Actions uses repository secrets for Docker Hub access and the Render deploy hook. Production database migrations are applied separately. See the [architecture and deployment notes](architecture.md#3-deployment).
- Android builds and compatible OTA updates are managed through Expo EAS. See the [Android distribution guide](EAS.md) and the [OTA workflow](../.github/workflows/eas-update.yml).

## Documentation

[README](../README.md) · [Architecture](architecture.md) · [API](api.md) · [Local setup](Local%20Setup.md) · [Testing](testing.md) · [Database design](database.md) · [Database migrations](db_migration.md) · [Android distribution](EAS.md)

## Feedback and team reflection

- Sprint 2 feedback reported an empty landing page. Sprint 3 added recommendations in Explore. Verify the experience on a new account before marking the feedback fully resolved. [Sprint 2 feedback](sprint2.md#feedback-received-on-palette) · [Recommendations PR](https://github.com/ArionKennedy/PaletteProject/pull/83)
- **Pending team input:** Confirm the feedback to include and add short responses to two of the course's final reflection prompts.

## Known limitations

- The app currently has no dedicated user profile screen.
- Each user has one personal library organized by media type. Users cannot create custom collections or playlists.
- Game recommendations and additional recommendation filters are still tracked as follow-up work. [Game recommendations](https://github.com/ArionKennedy/PaletteProject/issues/113) · [Additional filters](https://github.com/ArionKennedy/PaletteProject/issues/114)
- Automated tests use controlled authentication and provider responses. Final evaluator-build verification still needs to cover live sign-in, provider connectivity, and behaviour on a physical Android device.
