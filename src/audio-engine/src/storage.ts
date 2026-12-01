// Local-first storage in IndexedDB (ADR-0004). Built as its own module (js/storage.js),
// used by Headroom.Web through JS interop.
import { openDB, type DBSchema, type IDBPDatabase } from 'idb';

const DB_NAME = 'headroom';
/** Bump with a migration in upgrade() whenever the stores change. */
export const SCHEMA_VERSION = 2;

/** Common fields of synced records (ADR-0004). The rest is owned by Headroom.Core.Training. */
export interface StoredRecord {
  id: string;
  createdAt: string;
  updatedAt: string;
  [field: string]: unknown;
}

export interface ResultRecord extends StoredRecord {
  sessionId: string;
}

interface HeadroomDb extends DBSchema {
  settings: { key: string; value: unknown };
  /** Training sessions; totals are updated after every answer. */
  sessions: { key: string; value: StoredRecord; indexes: { createdAt: string } };
  /** One record per answered question; append-only. */
  results: { key: string; value: ResultRecord; indexes: { sessionId: string; createdAt: string } };
}

let db: Promise<IDBPDatabase<HeadroomDb>> | null = null;

function open(): Promise<IDBPDatabase<HeadroomDb>> {
  db ??= openDB<HeadroomDb>(DB_NAME, SCHEMA_VERSION, {
    upgrade(database, oldVersion) {
      if (oldVersion < 1) database.createObjectStore('settings');
      if (oldVersion < 2) {
        database.createObjectStore('sessions', { keyPath: 'id' }).createIndex('createdAt', 'createdAt');
        const results = database.createObjectStore('results', { keyPath: 'id' });
        results.createIndex('sessionId', 'sessionId');
        results.createIndex('createdAt', 'createdAt');
      }
    },
    // Another tab still has the old version open: let it go, so the upgrade there is not blocked forever.
    blocking() {
      void db?.then((open) => open.close());
      db = null;
    },
  }).catch((error: unknown) => {
    db = null;
    throw error;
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

/** Creates or updates a session. */
export async function putSession(session: StoredRecord): Promise<void> {
  await (await open()).put('sessions', session);
}

/** Adds an answered question. Fails if the id exists: results are never overwritten. */
export async function addResult(result: ResultRecord): Promise<void> {
  await (await open()).add('results', result);
}

/** The newest sessions first. */
export async function getRecentSessions(limit: number): Promise<StoredRecord[]> {
  const sessions: StoredRecord[] = [];
  let cursor = await (await open()).transaction('sessions').store.index('createdAt').openCursor(null, 'prev');
  while (cursor && sessions.length < limit) {
    sessions.push(cursor.value);
    cursor = await cursor.continue();
  }
  return sessions;
}

/** The answers of one session, in question order. */
export async function getSessionResults(sessionId: string): Promise<ResultRecord[]> {
  const results = await (await open()).getAllFromIndex('results', 'sessionId', sessionId);
  return results.sort((a, b) => Number(a['questionIndex']) - Number(b['questionIndex']));
}

