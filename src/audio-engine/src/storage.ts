// Local-first storage in IndexedDB (ADR-0004). Built as its own module (js/storage.js),
// used by Headroom.Web through JS interop.
import { openDB, type DBSchema, type IDBPDatabase } from 'idb';

const DB_NAME = 'headroom';
/** Bump with a migration in upgrade() whenever the stores change. */
export const SCHEMA_VERSION = 1;

interface HeadroomDb extends DBSchema {
  settings: { key: string; value: unknown };
}

let db: Promise<IDBPDatabase<HeadroomDb>> | null = null;

function open(): Promise<IDBPDatabase<HeadroomDb>> {
  db ??= openDB<HeadroomDb>(DB_NAME, SCHEMA_VERSION, {
    upgrade(database, oldVersion) {
      if (oldVersion < 1) database.createObjectStore('settings');
    },
  });
  return db;
}

/** Returns the stored value, or null if there is none. */
export async function getSetting(key: string): Promise<unknown> {
  return (await (await open()).get('settings', key)) ?? null;
}

export async function setSetting(key: string, value: unknown): Promise<void> {
  await (await open()).put('settings', value, key);
}

export async function deleteSetting(key: string): Promise<void> {
  await (await open()).delete('settings', key);
}
