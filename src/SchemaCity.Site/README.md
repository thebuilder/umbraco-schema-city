# SchemaCity.Site

A throwaway Umbraco site that references the SchemaCity project. Use it to run the extension in a
real backoffice and inspect the seeded graph. It is not part of the package and never ships.

It defaults to Umbraco 17.6.2 on .NET 10 and also builds against 18.1.1, and against Umbraco 19,
which runs on .NET 11 only. The version picks the framework:

```bash
dotnet run --project src/SchemaCity.Site -p:UmbracoVersion=18.1.1
dotnet run --project src/SchemaCity.Site -p:UmbracoVersion=19.0.0
```

The default command uses 17.6.2. The repository CI runs all three majors.

Run it from the repository root:

```bash
dotnet run --project src/SchemaCity.Site
```

It listens on https://localhost:44341 and http://localhost:61801. The launch profile sets the
environment to Development. On the first boot, unattended install creates a SQLite database at
`src/SchemaCity.Site/umbraco/Data/Umbraco.sqlite.db`. Stop the demo site before deleting
that database to reset it. This discards the demo site's schema and content.

## Demo credentials

These credentials are for this throwaway site only. They are in `appsettings.json` in plain text so
Umbraco can install unattended. Never reuse them anywhere.

- Email: admin@example.com
- Password: SchemaCity1234!

`Umbraco:CMS:Imaging:HMACSecretKey` in `appsettings.Development.json` is a fixed dev-only value, so
a Development boot stops generating one and rewriting `appsettings.json`. A first boot in another
environment still writes a generated key into `appsettings.json`; revert that file afterwards.

## Seed data

`Seed/SchemaSeeder.cs` runs only in Development, on the first boot of an install with no Document
Types. It creates 86 Document Types: 17 Element Types, 7 compositions, and 62 structure types.
They use 3 folders, 9 Data Types, 3 templates, 2 languages, and 193 content items. It also plants the findings
listed in `SchemaSeeder.PlantedFindings`, which the export writes to `medium-planted.json` for the
client findings test. The first articles store blocks in their Block List, Block Grid and rich text
properties, so the usage report has stored blocks to count; several offered Element Types, such
as Element Card, are never stored. Reset the demo database to seed again.

Every Development boot writes `medium.json` and `medium-usage.json` to
`src/SchemaCity/Client/core/fixtures/` for the dev harness, unless the database was seeded by an
older seed version: the site type carries the version in its description, and a mismatch logs a
warning and leaves the fixtures alone. Their timestamps are pinned to
2026-09-01 12:00 UTC, so a boot alone does not change the files. Their contents reflect the demo
installation, including any edits made in its backoffice.

## Client harness

The harness renders the same client against fixture JSON without starting Umbraco. Install the
workspace from the repository root and start Vite from the client directory:

```bash
pnpm install
cd src/SchemaCity/Client
pnpm dev
```

Open http://localhost:5173 for the city plan, or run `pnpm dev:city` for the 3D city. The harness
uses the checked-in small, medium and pathological fixtures.

## API routes

The backoffice calls these endpoints from the Settings section. All of them require the user's normal
Umbraco Settings section permission:

- `GET /umbraco/management/api/v1/schema-city/graph`
- `GET /umbraco/management/api/v1/schema-city/settings`
- `GET /umbraco/management/api/v1/schema-city/usage`
- `GET /umbraco/management/api/v1/schema-city/decisions`
- `PUT /umbraco/management/api/v1/schema-city/decisions/{findingId}` with `{ "reason", "fingerprint" }`
- `DELETE /umbraco/management/api/v1/schema-city/decisions/{findingId}`

A PUT records the finding as intentional for the signed-in user. It answers 400 for a malformed
finding id, a reason that is empty or longer than 500 characters, or a type that no longer exists,
and 409 when the fingerprint no longer matches the type, which means the page is older than the
schema. Decisions live in `umbracoKeyValue` under `SchemaCity.Decision.`; deleting the demo
database deletes them too.

The usage endpoint accepts `?refresh=true` to skip its one-minute cache. There is no generated API
client.
