# Database Design

The diagram uses the PostgreSQL table and column names from the [EF Core model snapshot](../backend/Migrations/PaletteDbContextModelSnapshot.cs). See the [migration guide](db_migration.md) for how to apply the schema. `COLLECTIONS` and `COLLECTION_ITEMS` exist in the schema for future use. My Library uses `USER_MEDIA_LOGS`.

## ER Diagram

```mermaid
erDiagram
    USERS {
        uuid UserId PK
        text ClerkId UK
        text Username
        text Email UK
        timestamptz DateJoined
    }

    MEDIA {
        uuid MediaId PK
        text Title
        date ReleaseDate "nullable"
        text Description "nullable"
        text PosterUrl "nullable"
        text MediaType
    }

    MOVIES {
        uuid MediaId PK,FK
        integer TmdbMovieId UK
        integer RuntimeMinutes "nullable"
        text[] Genres "nullable"
    }

    TV_SHOWS {
        uuid MediaId PK,FK
        integer TmdbTvId UK
        integer NumberOfSeasons "nullable"
    }

    BOOKS {
        uuid MediaId PK,FK
        text GoogleBooksId UK
        text ISBN "nullable"
    }

    GAMES {
        uuid MediaId PK,FK
        integer IgdbGameId UK
    }

    USER_MEDIA_LOGS {
        uuid LogId PK
        uuid UserId FK
        uuid MediaId FK
        text Status "nullable"
        timestamptz LoggedAt
    }

    REVIEWS {
        uuid ReviewId PK
        uuid UserId FK
        uuid MediaId FK
        integer Rating
        text Body "nullable"
        timestamptz CreatedAt
    }

    SEARCH_INTERACTIONS {
        uuid SearchInteractionId PK
        uuid UserId FK
        text ExternalId
        text MediaType
        text Type
        timestamptz OccurredAt
    }

    COLLECTIONS {
        uuid CollectionId PK
        uuid UserId FK
        text Name
        timestamptz CreatedAt
    }

    COLLECTION_ITEMS {
        uuid CollectionId PK,FK
        uuid MediaId PK,FK
        timestamptz AddedAt
    }

    MEDIA ||--o| MOVIES : is_a
    MEDIA ||--o| TV_SHOWS : is_a
    MEDIA ||--o| BOOKS : is_a
    MEDIA ||--o| GAMES : is_a

    USERS ||--o{ USER_MEDIA_LOGS : creates
    MEDIA ||--o{ USER_MEDIA_LOGS : logged_in

    USERS ||--o{ REVIEWS : writes
    MEDIA ||--o{ REVIEWS : receives
    USERS ||--o{ SEARCH_INTERACTIONS : generates

    USERS ||--o{ COLLECTIONS : owns
    COLLECTIONS ||--o{ COLLECTION_ITEMS : contains
    MEDIA ||--o{ COLLECTION_ITEMS : appears_in
```

## Database Relationships

The ER diagram uses Crow's Foot Notation to represent cardinality and optionality between entities.

### Relationship Notation

| Symbol | Meaning      |
| ------ | ------------ |
| `\|\|` | Exactly one  |
| `o\|`  | Zero or one  |
| `\|{`  | One or many  |
| `o{`   | Zero or many |

**Cardinality** describes the maximum number of related records (1:1, 1:N, M:N).

**Participation / Optionality** describes whether participation is mandatory (minimum 1) or optional (minimum 0).

### Relationships

**1. Media Specialization — Total and Disjoint**

- **Supertype:** `MEDIA`
- **Subtypes:** `MOVIES`, `TV_SHOWS`, `BOOKS`, `GAMES`
- **Relationship Type:** IS-A (Specialization/Generalization)
- The application persists a media record with its matching subtype. Each subtype has a primary key that also references `MEDIA.MediaId`. These constraints enforce at most one row in each subtype table per media record. The database has no cross-table constraint requiring exactly one subtype.

**2. Users and Media Logs — One-to-Many (1:N)**

- **User → Media Logs:** Zero or many logs (Optional).
- **Media → Media Logs:** Zero or many logs (Optional).
- **Each Media Log → User:** Exactly one user (Mandatory).
- **Each Media Log → Media:** Exactly one media record (Mandatory).
- `LoggedAt` is a PostgreSQL `timestamp with time zone` (`timestamptz`). My Library uses it to sort saves made on the same day. The [migration](../backend/Migrations/20261201165717_UpdateUserLoggedDateToTimeStamp.cs) converts older `LoggedDate` values to midnight UTC on the stored date.

**3. Users and Reviews — One-to-Many (1:N)**

- **User → Reviews:** Zero or many reviews (Optional).
- **Media → Reviews:** Zero or many reviews (Optional).
- **Each Review → User:** Exactly one user (Mandatory).
- **Each Review → Media:** Exactly one media record (Mandatory).
- A [unique index](../backend/Migrations/20261201202051_UniqueReviewPerUserAndMedia.cs) on `(UserId, MediaId)` allows one review per user and media item.

**4. Users and Collections — One-to-Many (1:N)**

- **User → Collections:** Zero or many collections (Optional).
- **Collection → User:** Exactly one user (Mandatory).

**5. Collections and Media — Many-to-Many (M:N)**

- **Collection → Media:** Zero or many media records (Optional).
- **Media → Collections:** Zero or many collections (Optional).
- Implemented in the schema through `COLLECTION_ITEMS`, which uses `(CollectionId, MediaId)` as a composite primary key. The app currently has no custom collection feature.
- Each collection item references exactly one collection and one media record (Mandatory).

**6. Users and Search Interactions — One-to-Many (1:N)**

- Each interaction references one user. The provider item is recorded by `MediaType` and `ExternalId`, so the item can be tracked before it is saved to My Library.
- A non-unique index on `(UserId, MediaType, ExternalId, Type)` supports finding a user's interactions for a provider item. Recommendations use this data as an input.

### Notes

- Mermaid ER diagrams cannot directly express Total and Disjoint specialization constraints. These constraints must be enforced separately in the database or application logic.
- Junction tables are used to represent many-to-many relationships.
- Media records are identified internally by `MediaId` and externally by provider-specific identifiers. EF Core stores the `MEDIA.MediaType` enum as text.
- External identifiers are unique within their respective media type and provider.
- The database stores media records only when needed for user interactions, rather than maintaining a complete catalogue of external media.
- People, studios, and genres have no dedicated tables. The movie subtype has an optional `Genres` array. Provider APIs supply metadata for search and detail displays.
- Additional tables may be introduced in future sprints if new features require persistent relationships or more complex local queries.

---

## External API and Database Integration

Palette uses a hybrid approach that combines external media APIs with PostgreSQL.

### Data Sources

**External Media APIs**

External APIs are responsible for providing searchable media catalogues and metadata.

- **[TMDB](https://developer.themoviedb.org/docs/getting-started):** Movies and TV shows, including titles, directors, creators, cast, genres, production companies, and posters.
- **[Google Books](https://developers.google.com/books/docs/v1/using):** Book metadata and search.
- **[IGDB](https://api-docs.igdb.com/):** Game metadata and search, through a Twitch app token (valid about 60 days, set manually, no refresh).

Media searches are performed against external APIs rather than being limited to records already stored in PostgreSQL.

**PostgreSQL**

PostgreSQL stores Palette-specific data, including:

- User profiles
- Media records referenced by user activity
- Media logs and tracking statuses
- User ratings and reviews
- Search interactions used by recommendations
- Schema tables reserved for future custom collections

This design avoids storing an entire external media catalogue while keeping user-generated data persistent.

### Data Storage Strategy

- Search results are retrieved from external APIs without automatically inserting them into PostgreSQL.
- When a user interacts with a media item through an action that requires persistence, the backend checks whether that media item already exists locally.
- If the media item does not exist, the backend creates records in `MEDIA` and the corresponding subtype table.
- If it already exists, the existing record is reused.
- Logs and reviews reference the internal `MediaId`. Search interactions use provider item identifiers.
- Detailed or updated metadata can be retrieved from external APIs when needed.

This approach prevents duplicate media records and reduces unnecessary storage and synchronization.

---

## Example Workflow: TMDB API and PostgreSQL

The following example illustrates how Palette uses TMDB to retrieve movie information and PostgreSQL to store user-related data.

**Scenario: A user searches for and saves _Inception_ to My Library.**

### 1. Search for Media

- The user searches for "Inception" in the React Native application.
- The frontend sends a search request to the ASP.NET backend.
- The backend queries the TMDB API and returns matching movies.
- Search results are displayed without immediately storing them in PostgreSQL.

### 2. Select a Movie

- The user selects _Inception_ from the search results.
- The backend retrieves additional movie details from TMDB, if needed.
- The frontend displays the movie's title, release date, poster, runtime, and description when available.
- These details are obtained from TMDB and do not require separate local tables for people, studios, or genres.

### 3. Save the Movie

- The user taps **+** beside the title to add _Inception_ to My Library.
- The backend checks whether the movie already exists in PostgreSQL using its TMDB movie ID.
- If the movie does not exist, new records are inserted into `MEDIA` and `MOVIES`.
- If the movie already exists, the existing media record is reused.
- A new record is created in `USER_MEDIA_LOGS`, linking the user to the movie.

### 4. Browse or Remove the Movie

- My Library reads the signed-in user's entries in `USER_MEDIA_LOGS` and joins them to the saved media metadata and provider IDs.
- The Movies preview displays the stored cover and can open the movie's detail page.
- Removing the item deletes the user's library entry. The shared media record and any reviews stay in the database.

### Planned Workflow: Search by Director or Studio

- The user selects a search field, such as Director or Production Company.
- The frontend sends the selected field and search query to the backend.
- The backend uses TMDB to resolve the director or company name to its unique external identifier.
- The backend retrieves matching movies or TV shows using the appropriate TMDB endpoints and available filters.
- Results are returned to the frontend without requiring locally stored people or studio records.
- Movie and TV show credit structures may differ, so creator and director searches are handled according to the available API data.

---

## Key Design Principles

**External APIs**

- Provide searchable media catalogues and detailed metadata.
- Support discovery and filtering without requiring complete local copies of media data.
- Serve as the primary source of external media information.

**PostgreSQL**

- Stores user-related information and selected media records.
- Maintains relationships between users, media, logs, reviews, and collections.
- Reuses existing media records when multiple users interact with the same item.

**ASP .NET Backend**

- Handles communication with external APIs.
- Processes search requests and normalizes responses where necessary.
- Manages database operations and application logic.
- Uses external identifiers to prevent duplicate media records.

**React Native Frontend**

- Provides interfaces for searching and browsing media.
- Displays information obtained from external APIs.
- Allows users to log, review, and organize media.

### Future Considerations

- Additional database tables may be introduced if recommendation algorithms or advanced filtering require locally stored metadata.
- External media information may be cached when necessary to improve performance and reduce repeated API requests.
- External API usage, attribution, caching, and data retention must follow the respective providers' terms.

**Media records are shared across users.** If multiple users log the same movie, Palette reuses the existing `MEDIA` record rather than creating duplicates.
