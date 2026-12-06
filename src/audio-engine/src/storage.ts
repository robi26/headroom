// Local-first storage in IndexedDB (ADR-0004). Built as its own module (js/storage.js),
// used by Headroom.Web through JS interop.
import { openDB, type DBSchema, type IDBPDatabase } from 'idb';
import { trackLevelCorrectionDb } from './trackLevel';

const DB_NAME = 'headroom';
/** Bump with a migration in upgrade() whenever the stores change. */
export const SCHEMA_VERSION = 3;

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

/** A user's own track, as .NET sees it (ADR-0006): everything but the audio itself. */
export interface TrackInfo {
  id: string;
  name: string;
  type: string;
  size: number;
  durationSeconds: number;
  /** Level correction to the pink-noise reference (ADR-0008). */
  gainDb: number;
  createdAt: string;
  updatedAt: string;
}

interface StoredTrack extends TrackInfo {
  /** The original file, never uploaded anywhere (ADR-0004). */
  blob: Blob;
}

/** Larger files take long to decode and a lot of memory once decoded (about 23 MB per stereo minute). */
export const MAX_TRACK_BYTES = 200 * 1024 * 1024;

interface HeadroomDb extends DBSchema {
  settings: { key: string; value: unknown };
  /** Training sessions; totals are updated after every answer. */
  sessions: { key: string; value: StoredRecord; indexes: { createdAt: string } };
  /** One record per answered question; append-only. */
  results: { key: string; value: ResultRecord; indexes: { sessionId: string; createdAt: string } };
  /** The user's own tracks with their audio. */
  tracks: { key: string; value: StoredTrack; indexes: { createdAt: string } };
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
      if (oldVersion < 3) database.createObjectStore('tracks', { keyPath: 'id' }).createIndex('createdAt', 'createdAt');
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

/** Every session, oldest first (for statistics). */
export async function getAllSessions(): Promise<StoredRecord[]> {
  return (await open()).getAllFromIndex('sessions', 'createdAt');
}

/** Every answer of every exercise, oldest first (for statistics; .NET parses them by their kind). */
export async function getAllResults(): Promise<ResultRecord[]> {
  return (await open()).getAllFromIndex('results', 'createdAt');
}

/** Whether the browser keeps the data even when space runs low, and how much it holds. */
export interface StorageStatus {
  /** False where the browser has no Storage API (then nothing can be asked). */
  supported: boolean;
  persisted: boolean;
  usageBytes: number;
  quotaBytes: number;
}

export async function storageStatus(): Promise<StorageStatus> {
  const storage = navigator.storage;
  if (!storage?.persisted || !storage.estimate) return { supported: false, persisted: false, usageBytes: 0, quotaBytes: 0 };
  const [persisted, estimate] = await Promise.all([storage.persisted(), storage.estimate()]);
  return { supported: true, persisted, usageBytes: estimate.usage ?? 0, quotaBytes: estimate.quota ?? 0 };
}

/**
 * Asks the browser to keep progress and tracks when space runs low (ADR-0004). Firefox asks the user;
 * Chromium decides by itself, e.g. for an installed app. Returns whether the data is now kept.
 */
export async function requestPersistence(): Promise<boolean> {
  return (await navigator.storage?.persist?.()) ?? false;
}

/**
 * Errors of importTrack carry a code .NET turns into text in the user's language (ADR-0014):
 * "headroom:<code>:<detail>".
 */
function importError(code: 'no-file' | 'too-large' | 'undecodable' | 'silent', detail = ''): Error {
  return new Error(`headroom:${code}:${detail}`);
}

/**
 * Imports the file chosen in a file input as a track. It is decoded once here, to reject files the
 * browser can't play and to measure its level; then the original file is stored as it is.
 */
export async function importTrack(input: HTMLInputElement, id: string): Promise<TrackInfo> {
  const file = input.files?.[0];
  input.value = ''; // choosing the same file again fires a new change event
  if (!file) throw importError('no-file');
  if (file.size > MAX_TRACK_BYTES) throw importError('too-large', String(MAX_TRACK_BYTES / 1024 / 1024));

  let audio: AudioBuffer;
  try {
    audio = await new OfflineAudioContext(1, 1, 48000).decodeAudioData(await file.arrayBuffer());
  } catch {
    throw importError('undecodable', file.name);
  }
  const channels = Array.from({ length: audio.numberOfChannels }, (_, i) => audio.getChannelData(i));
  const gainDb = trackLevelCorrectionDb(channels);
  if (gainDb === null) throw importError('silent', file.name);

  const now = new Date().toISOString();
  const track: StoredTrack = {
    id,
    name: file.name.replace(/\.[^.]+$/, ''),
    type: file.type,
    size: file.size,
    durationSeconds: Math.round(audio.duration * 10) / 10,
    gainDb,
    createdAt: now,
    updatedAt: now,
    blob: file,
  };
  await (await open()).add('tracks', track);
  return info(track);
}

/** All tracks, newest first, without their audio. */
export async function listTracks(): Promise<TrackInfo[]> {
  const tracks = await (await open()).getAllFromIndex('tracks', 'createdAt');
  return tracks.reverse().map(info);
}

const trackUrls = new Map<string, string>();

/** A URL the engine can load the track from (an object URL, valid until the page is reloaded). Null if the track is gone. */
export async function getTrackUrl(id: string): Promise<string | null> {
  const cached = trackUrls.get(id);
  if (cached) return cached;
  const track = await (await open()).get('tracks', id);
  if (!track) return null;
  const url = URL.createObjectURL(track.blob);
  trackUrls.set(id, url);
  return url;
}

export async function deleteTrack(id: string): Promise<void> {
  await (await open()).delete('tracks', id);
  const url = trackUrls.get(id);
  if (url) URL.revokeObjectURL(url);
  trackUrls.delete(id);
}

function info({ blob: _blob, ...track }: StoredTrack): TrackInfo {
  return track;
}
