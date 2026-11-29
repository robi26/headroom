# 0004. Local-first storage, sync later

- Status: Accepted
- Date: 2026-11-29

## Context

v1 has no accounts and no backend. Users still need progress history, statistics and their own imported tracks. Cross-device sync and accounts may come later.

## Decision

- All data lives in the browser in **IndexedDB**, behind a small storage interface in C# (`IProgressStore`, `ITrackLibrary`) with a TS implementation (using the `idb` wrapper).
- Imported user tracks are stored as the original file blob in IndexedDB (or OPFS if size limits bite) and never leave the device.
- The app is a PWA and works offline.
- Records are **sync-ready** from day one:
  - client-generated GUID ids, `createdAt` / `updatedAt` in UTC
  - append-only exercise results (one record per answered question), so a later merge is a union, not a conflict
  - a `schemaVersion` on the database with explicit migrations
- Export / import of all progress as a JSON file, so data is portable before any sync exists.

## Consequences

- No hosting costs or privacy obligations for user data in v1.
- Clearing site data deletes progress; the UI should offer export and request persistent storage (`navigator.storage.persist()`).
- A future sync ADR adds an ASP.NET Core API + database that reuses `Headroom.Core` and the same record shapes.
