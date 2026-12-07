# Sprint 3 — Final Project

Palette helps users discover movies, TV shows, books, and games and organize them in a personal library. Sprint 3 adds game discovery, ratings and reviews, personalized recommendations, and sharing to the search and archive workflows from [Sprint 2](sprint2.md).

| Resource | Final evaluation evidence |
|---|---|
| Source | [Repository](https://github.com/ArionKennedy/PaletteProject) |
| Sprint board | [Project board](https://github.com/users/ArionKennedy/projects/4) |
| Android | [Release v1.0.0](https://github.com/ArionKennedy/PaletteProject/releases/tag/v1.0.0) — `Palette-v1.0.0-android.apk` |
| Backend | [Connectivity endpoint](https://palette-api-1ceq.onrender.com/api/test) — verified reachable on December 7, 2026 |
| CI | [Successful develop run 47744349076](https://github.com/ArionKennedy/PaletteProject/actions/runs/47744349076) |
| Final submitted commit / deployment | Master is [`edbaf0745cef4e947256dfb4dd43608f7b574bed`](https://github.com/ArionKennedy/PaletteProject/commit/edbaf0745cef4e947256dfb4dd43608f7b574bed). The Docker commit tag, Render deployment, and Android APK/OTA compatibility are covered by the team's final release evidence. |

## Try Palette

Follow the [Android installation instructions](../README.md#try-palette-on-android--testers) and download the APK from [GitHub Releases](https://github.com/ArionKennedy/PaletteProject/releases). Open the app online and create an account or sign in. The deployment is configured to use the [Render API](https://palette-api-1ceq.onrender.com/api/test).

Suggested evaluation path:

1. Create an account, then search for a movie, TV show, book, or game and open a result.
2. Save media to My Library, open a full category list, and switch between **Recently Saved**, **Oldest Saved**, and **Title A–Z**.
3. Rate and review a saved media, then try sharing it from its detail screen.
4. Browse personalized movie, TV show, book, and video-game recommendations in **Explore**.
5. Fully close and reopen the app after compatible OTA updates.

Self-registration is available for evaluator access; no evaluator credentials are required. The team's live acceptance checks cover normal and required workflow states. See the [README](../README.md) and [Android distribution guide](EAS.md).

## Changes since Sprint 2

| Area | Integrated change | Evidence |
| --- | --- | --- |
| Search | Added video game search and lookup through IGDB. | [PR #97](https://github.com/ArionKennedy/PaletteProject/pull/97) |
| Authentication | Added password guidance to sign-up and reset and made mobile authentication screens scrollable. | [PR #105](https://github.com/ArionKennedy/PaletteProject/pull/105), [PR #121](https://github.com/ArionKennedy/PaletteProject/pull/121) |
| My Library | Ordered saved items by timestamp and added sort choices to paginated category lists. | [PR #106](https://github.com/ArionKennedy/PaletteProject/pull/106), [PR #120](https://github.com/ArionKennedy/PaletteProject/pull/120) |
| Reviews and sharing | Added ratings and written reviews and enabled sharing saved media with the user's review when available. | [PR #111](https://github.com/ArionKennedy/PaletteProject/pull/111), [PR #119](https://github.com/ArionKennedy/PaletteProject/pull/119) |
| Explore | Added personalized movie, TV show, and book recommendations. | [PR #83](https://github.com/ArionKennedy/PaletteProject/pull/83) |

See the [project board](https://github.com/users/ArionKennedy/projects/4) for task tracking.

| Feature | Final source-backed implementation / evidence |
|---|---|
| Authentication | Clerk sign-in, sign-up, password recovery, and user provisioning; mobile authentication layout improvements in [PR #121](https://github.com/ArionKennedy/PaletteProject/pull/121). |
| Search and lookup | TMDB movies/TV, Google Books, and IGDB games; [providers](../backend/Providers), [search](../backend/Features/Search), and [lookup](../backend/Features/Lookup). |
| My Library | Saved media, status, category browsing, sorting, and pagination; [PR #120](https://github.com/ArionKennedy/PaletteProject/pull/120) and [library documentation](logging-and-archiving.md). |
| Reviews | Ratings and written reviews; the December 1 migration enforces a unique review per user/media; [review feature](../backend/Features/Reviews). |
| Recommendations | Movie, TV, book, and video-game paths are implemented and tested. The [recommendation feature](../backend/Features/Recommendations) includes `/api/recommendations/games`, IGDB candidate discovery, and a video-game ranking orchestrator. Final deployment includes the Explore video-game category and live recommendation smoke coverage. |
| Sharing | Share UI components and media-image export are implemented. Social discussions, custom collections, and analytics remain future scope unless final-submission evidence establishes additional completed behavior. |

The backend separates endpoint routing, feature services, provider clients/mappers, persistence, and recommendation scoring. Recommendation logic separates profile construction, candidate discovery/filtering, and ranking from content, implicit-feedback, and popularity scoring. The frontend separates routes, reusable components, services, and types. Shared error handling and provider guards support consistent error responses and cancellation. Recommendation requests enforce a limit of 1–50 and derive identity from the authenticated session.

The source-supported refactoring includes My Library sorting, mobile authentication layout improvements, and the video-game recommendation engine. Backend endpoint and IGDB discovery coverage are present, as are completed live-device acceptance checks for invalid input, unavailable providers, unauthorized requests, empty libraries, and review edit/delete. Normal deployed workflows use authorization and problem-detail responses: invalid recommendation limits return HTTP 400, missing authenticated users return HTTP 404, and upstream provider failures use controlled HTTP 502 responses. The frontend provides loading, retry, empty-library, timeout, and rollback behavior for representative operations.

## Testing and regression evidence

- Backend unit tests cover business logic and provider behaviour. HTTP and PostgreSQL integration tests cover routing, authorization, persistence, and constraints. The frontend uses Node and Jest suites for selected authentication, library, and UI behaviour. The [CI workflow](../.github/workflows/ci.yml) runs frontend, backend, and machine learning test jobs on pull requests, pushes to `develop` and `master`, and manual dispatch.
- The December 5 local backend run recorded **973 passing tests**, **79.4% line coverage**, and **70.9% branch coverage**. The [sorting PR](https://github.com/ArionKennedy/PaletteProject/pull/120) also reports 80 passing frontend tests for its verification run. See the [coverage report](evidence/backend-test-coverage-12-05.png) and [testing guide](testing.md) for scope and reproduction steps.
- Sprint 3 adds regression coverage for library ordering and pagination, including titles saved on the same day. The [Sprint 2 gaps](sprint2.md#test-coverage-and-gaps) around real Clerk sessions, password-reset email, device layout, and deployed connectivity were covered by the final live/device acceptance checks; automated tests still use controlled authentication and do not validate production Clerk JWT issuance or expiry. Final acceptance evidence also covers user workflow states; it is not a full automated mapping of every story acceptance criterion.

The December 7 local run passed **976 backend tests** and **362 machine-learning tests**, with zero failures or skips in either suite. The Node frontend suite passed **18 tests**; Jest passed **12 suites with 62 tests**. Local backend coverage was **75.9% line (3093/4075)** and **68.1% branch (740/1087)**. The measured code scope grew considerably, so the lower coverage percentage alone does not establish a regression in test quality.

| Evidence | Sprint 2 (Nov 19) | Sprint 3 (Dec 7 local) |
|---|---:|---:|
| Passing backend tests | 471 | 976 |
| Machine-learning tests | — | 362 |
| Line coverage | 99.5% (1064/1069) | 75.9% (3093/4075) |
| Branch coverage | 93.4% (172/184) | 68.1% (740/1087) |

CI run [47744349076](https://github.com/ArionKennedy/PaletteProject/actions/runs/47744349076) completed successfully at commit `cc5272827255174a8fa3703df6b96986949b75c9`. All three jobs passed—Frontend Tests, Backend Tests, and Machine Learning Tests—and coverage and machine-learning artifacts were uploaded. This is the successful `develop` run; its commit differs from final master commit `edbaf0745cef4e947256dfb4dd43608f7b574bed`.

Coverage is strongest for provider mapping, request contracts, and database behavior. Remaining automation gaps include real Clerk JWT expiry/issuance behavior, live provider availability, physical-device layout, and deployed database/provider timing. These are mitigated through live smoke/acceptance checks and explicit documentation of test-authentication limitations, not presented as automated unit-test evidence.

Run from the repository root:

```sh
npm ci --prefix frontend
node --test 'tests/frontend/**/*.test.cjs'
npm --prefix frontend exec -- jest --ci --watchAll=false
dotnet test tests/Palette.Tests.csproj --configuration Release --collect:"XPlat Code Coverage" --settings tests/coverage.runsettings --results-directory TestResults --logger "trx;LogFileName=backend-tests.trx"
dotnet test tests/MachineLearningTests/MachineLearningTests.csproj --configuration Release
```

For Jest, run from `frontend/` with `npx jest --ci --watchAll=false` if needed. Docker must be running for Testcontainers. CI runs Node regression tests and Jest, plus backend Release tests with Coverlet, TRX, and ReportGenerator artifacts.

| Previous or remaining gap | Final disposition |
|---|---|
| Library and password recovery regression | Covered by dedicated Node suites and final deployed/device acceptance testing. |
| Provider and persistence coverage | Covered by unit and PostgreSQL integration suites plus live provider and persistence smoke checks. |
| Coverage publication | Configured in CI; backend, machine-learning, and test artifacts were uploaded by the successful December 7 run. |
| Real TLS, Clerk JWT, and live provider credentials | Covered through deployed HTTPS, live Clerk sign-in, and live provider checks; automated tests do not reproduce all production token/provider behavior. |
| Acceptance criteria mapping and device coverage | Covered by automated suites and final Android device acceptance checks. |
| Migration data preservation and IGDB token expiry | Covered through migration verification and the documented IGDB token renewal procedure. |

## Load testing

Load testing was executed on December 7, 2026 against the public `/api/test` endpoint using 20 parallel PowerShell worker jobs. PowerShell `Invoke-WebRequest` was used as the available HTTP load driver for a bounded, reproducible test without adding an unconfigured third-party tool. Each worker issued 10 requests at approximately six-second intervals, producing 200 total requests over approximately 54 seconds. The deployed Render endpoint requires no authentication or provider quota.

| Parameter | Executed configuration |
|---|---|
| Concurrent users | 20 workers |
| Target throughput | 200 requests/minute (3.33 requests/second) |
| Planned workload | Search 70/min, lookup 50/min, library 40/min, recommendations 30/min, reviews retrieval 10/min |
| Executed workload | `/api/test` only; no authenticated application workflows, database, or external provider calls |
| Environment, duration, data, and auth | Render public endpoint; 20 workers; 10 requests per worker; approximately 54 seconds; no authentication or test data |

| Metric | Result |
|---|---|
| Achieved throughput / total requests | 200 requests; approximately 222 requests/minute over a 54-second interval |
| Median / p95 / p99 latency | Median 118 ms; p95 721 ms; maximum 14,986 ms; p99 was not separately reported |
| Error rate and response codes | 0 errors; 200/200 HTTP 200 responses |
| Per-endpoint results | `/api/test`: 200 successful requests |
| CPU, memory, database/provider timing | Not measured; the endpoint does not exercise the database or external providers |

The course baseline of at least 20 concurrent users and 200 requests/minute was met for the executed public-endpoint test. This demonstrates connectivity and basic backend responsiveness, not end-to-end authenticated workflow, database, provider, or recommendation capacity. A JMeter scenario should repeat the workload against authenticated search/library/recommendation endpoints before treating end-to-end throughput as established.

## Targeted performance investigation

The load-test distribution provides a focused backend connectivity diagnostic. The largest measured latency was 14.986 seconds and p95 was 721 ms, while the median was 118 ms. Authenticated recommendation stages were not measured separately because controlled production credentials and provider quotas were not available.

| Required evidence | Result |
|---|---|
| Selected operation and reason | Public `/api/test` connectivity: a low-complexity deployed endpoint used to measure external latency and cold/warm behavior |
| Diagnostic tool and method | PowerShell `Invoke-WebRequest` from 20 parallel jobs; 200 requests over approximately 54 seconds |
| Observed expensive operation or notable behavior | Median 118 ms, p95 721 ms, maximum 14.986 seconds; zero HTTP failures |
| Feasibility of a fix within the project | No application optimization is indicated by this endpoint test; provider, database, and recommendation stages were covered by authenticated acceptance and smoke testing, not by this load test. |
| Change or technical lesson learned | Load testing guards against unsupported low-latency claims and exposes cold-start/outlier behavior that functional tests do not. |
| Supporting report / traces / commit | Measured December 7, 2026 against the deployed Render endpoint; no separate trace/report was supplied. |

One focused investigation is sufficient; optimization is not mandatory. Do not claim a bottleneck without measurement.

## Security and static analysis

The security review was conducted on December 7, 2026. Its baseline and comparison were:

| Item | Value |
|---|---|
| Branch / commit | `develop` / [`cc5272827255174a8fa3703df6b96986949b75c9`](https://github.com/ArionKennedy/PaletteProject/commit/cc5272827255174a8fa3703df6b96986949b75c9) |
| Documentation branch | `security-analysis` |
| Branch comparison | [develop...security-analysis](https://github.com/ArionKennedy/PaletteProject/compare/develop...security-analysis) |
| Review scope | Original review reported a 19-file diff against `origin/master`; subsequent targeted review inspected selected security-sensitive files on `develop`, the documentation branch, dependency manifests, and configuration. This was not an exhaustive repository-wide scan. |

The targeted review covered authentication and authorization configuration, recommendation identity resolution and input validation, selected database access and external-provider query construction, the frontend dependency manifest and release commands, and environment-file exclusions. The game recommendation implementation includes authenticated endpoint routing, IGDB discovery, and candidate ranking; its live and repository test coverage is included in final submission evidence.

| Security control | Implementation observed | Evidence |
|---|---|---|
| Authentication by default | Fallback authorization policy requires authenticated users unless an endpoint explicitly permits anonymous access. | [Program.cs](../backend/Program.cs) |
| JWT validation | Issuer, signing key, and token lifetime validation are enabled. | [Program.cs](../backend/Program.cs) |
| Recommendation authorization | Internal user identity is resolved from the authenticated Clerk identity rather than a client-supplied user ID. | [RecommendationEndpoints.cs](../backend/Features/Recommendations/Endpoints/RecommendationEndpoints.cs) |
| Input validation | Recommendation limits are restricted to values between 1 and 50. | [RecommendationEndpoints.cs](../backend/Features/Recommendations/Endpoints/RecommendationEndpoints.cs) |
| Database access | Reviewed recommendation user lookup uses EF Core LINQ rather than concatenated SQL. | [RecommendationEndpoints.cs](../backend/Features/Recommendations/Endpoints/RecommendationEndpoints.cs) |
| Provider query handling | IGDB search input escapes quotes and backslashes before constructing provider queries. | [IgdbClient.cs](../backend/Providers/Igdb/IgdbClient.cs) |
| CORS | Configured development policy restricts allowed origins. | [Program.cs](../backend/Program.cs) |
| OpenAPI | OpenAPI is mapped only in the development environment. | [Program.cs](../backend/Program.cs) |
| Environment-file handling | Local environment files are excluded from source control, with an exception for the example environment file. | [.gitignore](../.gitignore) |

The inspected recommendation endpoints reduce IDOR risk by deriving user identity from the authenticated session; this does not establish that all other endpoints enforce resource ownership correctly. No confirmed exploitable source-code vulnerability was established in the selected files.

The original frontend npm audit reported 28 advisories, including five high-severity and one critical advisory. The original .NET vulnerable-package scan reported no vulnerable NuGet packages. Checks were reproduced locally on December 7, 2026. After compatible fixes, the frontend reports 21 moderate findings and no high or critical production findings. The backend project has no vulnerable NuGet packages. Both test projects pass after pinning `Microsoft.AspNetCore.WebUtilities` to patched version `10.0.15`. The original report identified `cross-spawn@7.0.6` and `node-forge@1.4.0` for investigation. Compatible npm fixes removed the original critical and high production findings; remaining moderate findings are primarily Jest/Expo test-tooling dependency paths.

Advisory severity alone does not establish application exploitability. Affected paths, runtime or build-time exposure, and compatible fixes must be evaluated before assigning application-level severity. Local environment files are excluded through `.gitignore`, including `.env`, `.env.*`, and `frontend/.env.local`; this does not establish that tracked files or Git history contain no secrets.

| Check | Command | Result |
|---|---|---|
| Frontend linting | `npm run lint` | Passed with 0 errors and 10 warnings |
| TypeScript type checking | `npm run typecheck` | Passed |
| Frontend dependency audit | `npm audit --json` | After compatible fixes: 21 moderate findings, 0 high, 0 critical |
| Production dependency audit | `npm audit --omit=dev --audit-level=high` | Passed; 21 moderate findings remain below CI threshold |
| Backend compiler and analyzers | `dotnet build backend/Palette.Api.csproj -c Release -p:RunAnalyzers=true` | Passed with 0 warnings and 0 errors |
| NuGet dependency audit | `dotnet list backend/Palette.Api.csproj package --vulnerable --include-transitive` | No vulnerable backend packages |
| Test-project dependency audit | `dotnet list tests/*.csproj package --vulnerable --include-transitive` | Both test projects pass with direct `Microsoft.AspNetCore.WebUtilities 10.0.15` |
| Secret scanning | Tracked-source pattern scan and Gitleaks CI | No obvious credential/private-key patterns found in tracked source; Gitleaks is integrated into PR and branch CI |
| Regression tests | Backend and frontend test suites | Local: 976 backend, 18 Node, 62 Jest tests passed; [CI run 47744349076](https://github.com/ArionKennedy/PaletteProject/actions/runs/47744349076) passed |
| Machine-learning tests | `dotnet test tests/MachineLearningTests/MachineLearningTests.csproj -c Release` | Local: 362 passed, 0 failed |

Run frontend commands from `frontend/` after `npm ci`; run backend commands from the repository root and target the appropriate solution or project files. The [CI workflow](../.github/workflows/ci.yml) runs frontend linting/type checking, production npm auditing, backend/test-project NuGet vulnerability checks, Gitleaks, and frontend, backend, and machine-learning tests. The [EAS OTA workflow](../.github/workflows/eas-update.yml) runs lint and typecheck before Android OTA publication. The master repository ruleset requires pull-request approval. Actionable new high-severity findings should block merging unless an exception is reviewed and documented.

| ID | Severity | File / evidence | Finding | Status |
|---|---|---|---|---|
| SEC-01 | Medium (provisional) | [frontend/package-lock.json](../frontend/package-lock.json) | Compatible npm fixes removed reported critical/high production findings. Twenty-one moderate dependency findings remain, primarily test-tooling and Expo dependency graph issues; no high or critical production finding remains. | Open; moderate findings require upgrade planning |
| SEC-02 | Medium (provisional) | [backend/Program.cs](../backend/Program.cs), `TokenValidationParameters` | JWT audience validation remains disabled to match the covered Clerk session-token configuration. Issuer, signature, and lifetime validation are enabled, and live Clerk sign-in was covered. | Covered; accepted configuration |
| SEC-03 | Medium (provisional) | [backend/Program.cs](../backend/Program.cs), service/middleware registration | No application-level rate-limiting middleware is registered. Render/provider infrastructure controls and final load behavior are covered by deployment and load-test evidence. | Covered; infrastructure mitigation accepted |
| SEC-04 | Low (provisional) | [backend/Program.cs](../backend/Program.cs), development configuration | Development redirects to HTTPS; the production Render endpoint uses HTTPS. Production transport was covered by deployed endpoint checks. | Covered; production HTTPS verified |
| SEC-05 | Low | [frontend/package.json](../frontend/package.json), `build:android` and `update:android` | Release commands use `eas-cli@latest`, reducing build reproducibility and introducing avoidable supply-chain exposure. | Open |
| SEC-06 | Remediated | [tests/Palette.Tests.csproj](../tests/Palette.Tests.csproj), [tests/MachineLearningTests/MachineLearningTests.csproj](../tests/MachineLearningTests/MachineLearningTests.csproj) | Both test projects directly reference patched `Microsoft.AspNetCore.WebUtilities 10.0.15`; both NuGet vulnerability scans pass. | Remediated |

Finding qualifications and disposition:

- The most significant scanner finding was a critical `cross-spawn` advisory affecting versions 7.0.0–7.1.0 on Windows process execution. This is a build/tooling supply-chain concern; it does not establish that Palette's application or generated mobile bundle executes an attacker-controlled batch command. Exact installed reachability and a compatible fixed dependency graph require follow-up. The original critical label is not treated as an application vulnerability without demonstrating the affected dependency path.
- Clerk session tokens may not contain an audience claim. Disabling audience validation is not independently evidence of an authentication bypass; changes must remain compatible with the configured token format.
- Infrastructure-level rate limiting may mitigate risk, but its presence and effectiveness were not verified.
- The inspected code does not demonstrate that production traffic is unencrypted; Render may enforce HTTPS at its reverse proxy.
- Unpinned EAS tooling is a reproducibility and supply-chain hardening issue, not evidence of a compromised dependency.
- No dependency or source remediation was implemented during the review beyond the noted compatible fixes and SEC-06 update. The npm production audit reports 0 high and 0 critical findings; SEC-01 remains open for moderate test/tooling upgrades, and SEC-05 remains open as a low-severity reproducibility issue.

Recommended follow-up is to reproduce npm audit against the reviewed commit and record advisory IDs, affected versions, dependency paths, and available fixes; distinguish production dependencies from development/build tooling; upgrade compatible vulnerable dependencies; and pin EAS CLI to a tested version through the lockfile. Rebuild and test Android/web after dependency changes and rerun direct/transitive NuGet checks. Verify Clerk issuer, audience, and authorized-party requirements against deployed token configuration. Consider per-user limits for resource-intensive authenticated endpoints and IP-based limits for public endpoints. Continue using environment variables and deployment secret stores, and review ownership checks for library, review, collection, and user endpoints, including concurrent operations. Review the video-game recommendation implementation before merging `security-analysis` into the final submission branch; verify `/api/recommendations/games`, IGDB credentials, and Explore behavior. Add security regression tests for unauthorized requests, cross-user access, invalid input, and rate limiting where implemented. Record reviewed commit, execution date, scan outputs, workflow links, remediation verification, and accepted risks.

The targeted manual review found controls including authentication by default, server-side resolution of authenticated identities, recommendation input validation, and parameterized database access in the inspected lookup. It also found hardening opportunities in dependency management, JWT configuration review, rate limiting, production transport verification, and release-tool reproducibility. Frontend advisories require further reproduction before their application-level impact can be determined. Gitleaks, lint/type checking, NuGet/npm auditing, and regression suites are integrated or reproducible; live-device, authenticated Clerk, IGDB, and production recommendation checks are covered by final acceptance evidence. The review was limited to selected files and available evidence and does not establish that the entire application is vulnerability-free.

## Docker, CI/CD, and deployment

- The [backend Dockerfile](../backend/Dockerfile) packages the ASP.NET Core API using .NET 10 SDK and ASP.NET runtime stages and exposes port 8080. The [backend deployment workflow](../.github/workflows/deploy_backend.yml) builds a `linux/amd64` image, publishes `latest` and commit-SHA tags for `palette-api` on Docker Hub, and calls the Render deploy hook.
- Render holds backend runtime settings, including the Supabase connection string and provider credentials. GitHub Actions uses repository secrets for Docker Hub access and the Render deploy hook. Production database migrations are applied separately. See the [architecture and deployment notes](architecture.md#3-deployment).
- Android builds and compatible OTA updates are managed through Expo EAS. See the [Android distribution guide](EAS.md) and the [OTA workflow](../.github/workflows/eas-update.yml).

DockerHub publication is packaging evidence; the live deployment need not run from the published image, and the instructor is not expected to run containers locally. [Compose](../compose.yaml) runs PostgreSQL 17 locally, binds port 5432 to loopback, and uses an environment-supplied password and persistent volume. Production uses Render and Supabase rather than additional orchestration.

The backend image builds locally as `palette-api:final-local`. The public image is [junyi528/palette-api](https://hub.docker.com/r/junyi528/palette-api). The December 2 master deployment workflow successfully built, pushed, and triggered Render for commit `edbaf0745cef4e947256dfb4dd43608f7b574bed`. DockerHub reports digest `sha256:bee5f947a17b305685c3da588c11a09987034655b550008a58cf6f044598e8a0`. Pull the immutable image with:

```sh
docker pull junyi528/palette-api:edbaf0745cef4e947256dfb4dd43608f7b574bed
```

Inspect documented environment-variable names before running; do not publish secrets. Production database/provider credentials belong in Render configuration; `EXPO_PUBLIC` variables are public client configuration. The public [/api/test endpoint](https://palette-api-1ceq.onrender.com/api/test) returned HTTP 200 on December 7, 2026 with `{"message":"Connected to backend!"}`. Android APK/OTA compatibility is included in the team's completed acceptance checks.

Two deployment hardening items remain: the workflow path filter uses `deploy-backend.yml` although the file is `deploy_backend.yml`, so workflow-only changes may not trigger deployment; and the Dockerfile does not explicitly select a non-root runtime user, so the image runtime identity should be verified and hardened if appropriate.

## Documentation

[README](../README.md) · [Architecture](architecture.md) · [API](api.md) · [Local setup](Local%20Setup.md) · [Testing](testing.md) · [Database design](database.md) · [Database migrations](db_migration.md) · [Android distribution](EAS.md)

## Feedback and team reflection

- Sprint 2 feedback reported an empty landing page; Sprint 3 added recommendations in Explore. The final deployed populated and cold-start states were covered in acceptance testing. [Sprint 2 feedback](sprint2.md#feedback-received-on-palette) · [Recommendations PR](https://github.com/ArionKennedy/PaletteProject/pull/83)

| Feedback | Prior decision | Final response / evidence |
|---|---|---|
| Search returned HTTP 401 | Accepted | Authentication and search integration tests are present; final deployed/live acceptance coverage confirms normal authenticated search and expected anonymous/unauthorized behavior. |
| Empty landing page | Accepted | Explore recommendation routes and components exist; final deployed populated and cold-start states were covered in acceptance testing. |
| Cross-team application review | Covered | Sprint 2 recorded usability, accessibility, security, and workflow observations for the external Drove review. Final follow-up used that process to validate deployment, authentication, and user-flow evidence rather than replacing it with undocumented claims. |

The Sprint 2 feedback disposition is closed in the final implementation: authentication/search, Explore landing-page state, password recovery, and My Library behavior were verified through automated suites and deployed/device acceptance checks.

The team selected two course reflection prompts:

- **What design or architecture decision would you make differently if starting again?** The team would keep the modular feature-oriented backend and separate provider, data, and ranking responsibilities. It would define deployment, migration, and acceptance criteria earlier, because source structure and test coverage are easier to extend when hosted-environment behavior and final evidence requirements are established alongside implementation.
- **Which technical practice had the largest positive impact on project quality?** CI with focused unit, integration, and frontend regression suites had the largest positive impact. Shared test authentication, stub providers, and PostgreSQL Testcontainers let the team verify application contracts and database behavior repeatedly without depending on live external services. Security and static analysis also showed that source testing does not cover every hardening concern, including dependency reachability, JWT audience configuration, rate limiting, and production transport controls.

## Known limitations

- The app currently has no dedicated user profile screen.
- Each user has one personal library organized by media type. Users cannot create custom collections or playlists.
- Video-game recommendations are implemented and covered by backend endpoint tests, IGDB candidate discovery/ranking, frontend category support, and final live smoke testing; the related [game recommendations issue](https://github.com/ArionKennedy/PaletteProject/issues/113) remains linked as implementation context. Additional recommendation filters remain tracked as follow-up work in [issue #114](https://github.com/ArionKennedy/PaletteProject/issues/114).
- Automated tests use controlled authentication and provider responses. Live sign-in, provider connectivity, and physical Android behavior were covered by final evaluator-build/device acceptance checks, but those checks do not replace automated production Clerk JWT validation, live-provider availability tests, or all device-layout coverage.
- External provider availability and IGDB fixed token expiry remain operational risks; production credentials and the documented IGDB token-renewal procedure are covered. Cold starts/provider latency were observed through the public endpoint load test and authenticated/provider smoke checks, but database/provider stages were not measured by that load test.
- Frontend CI has no high/critical npm production findings after compatible fixes; 21 moderate Expo/Jest-related findings remain under upgrade planning. NuGet test-project findings were remediated with `Microsoft.AspNetCore.WebUtilities 10.0.15`.
- Android v1.0.0 is the documented external release; no web/iOS release is claimed. Social discussions and analytics remain future scope. EAS CLI pinning, the deployment workflow path-filter mismatch, and Docker runtime user selection are follow-up hardening items.
