import Dexie, { type EntityTable } from 'dexie'
import type { ReportDocument } from './types'
export interface SavedReport { id: string; savedAt: string; report: ReportDocument }
export interface SavedArtifact { key: string; reportId: string; artifactId: string; contentType: string; sha256: string; content: Blob }
class CivilSiteOfflineDatabase extends Dexie {
  savedReports!: EntityTable<SavedReport, 'id'>
  evidenceArtifacts!: EntityTable<SavedArtifact, 'key'>
  constructor() {
    super('civil-site-intelligence')
    this.version(1).stores({ savedReports: 'id, savedAt, report.updatedAt' })
    this.version(2).stores({ savedReports: 'id, savedAt, report.updatedAt', evidenceArtifacts: 'key, reportId, artifactId' })
  }
}
const database = new CivilSiteOfflineDatabase()
const deviceKey = 'civil-site-device-id'
export function getOfflineDeviceId() {
  let value = localStorage.getItem(deviceKey)
  if (!value) { value = crypto.randomUUID(); localStorage.setItem(deviceKey, value) }
  return value
}
export const offlineReports = {
  save: async (report: ReportDocument, artifacts: SavedArtifact[] = []) => database.transaction('rw', database.savedReports, database.evidenceArtifacts, async () => {
    await database.savedReports.put({ id: report.id, savedAt: new Date().toISOString(), report })
    await database.evidenceArtifacts.where('reportId').equals(report.id).delete()
    if (artifacts.length) await database.evidenceArtifacts.bulkPut(artifacts)
  }),
  remove: async (id: string) => database.transaction('rw', database.savedReports, database.evidenceArtifacts, async () => {
    await database.savedReports.delete(id)
    await database.evidenceArtifacts.where('reportId').equals(id).delete()
  }),
  get: async (id: string) => (await database.savedReports.get(id))?.report,
  getArtifact: async (reportId: string, artifactId: string) => {
    const key = `${reportId}:${artifactId}`
    const artifact = await database.evidenceArtifacts.get(key)
    if (!artifact) return undefined
    const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', await artifact.content.arrayBuffer()))
    const actual = Array.from(digest, value => value.toString(16).padStart(2, '0')).join('')
    if (actual !== artifact.sha256.toLowerCase()) { await database.evidenceArtifacts.delete(key); return undefined }
    return artifact.content
  },
  list: async () => database.savedReports.orderBy('savedAt').reverse().toArray(),
  clear: async () => { await database.transaction('rw', database.savedReports, database.evidenceArtifacts, async () => { await database.savedReports.clear(); await database.evidenceArtifacts.clear() }); localStorage.removeItem(deviceKey) },
}
