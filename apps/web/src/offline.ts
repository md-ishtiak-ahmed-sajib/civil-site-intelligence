import Dexie, { type EntityTable } from 'dexie'
import type { ReportDocument } from './types'
export interface SavedReport { id: string; savedAt: string; report: ReportDocument }
class CivilSiteOfflineDatabase extends Dexie {
  savedReports!: EntityTable<SavedReport, 'id'>
  constructor() { super('civil-site-intelligence'); this.version(1).stores({ savedReports: 'id, savedAt, report.updatedAt' }) }
}
const database = new CivilSiteOfflineDatabase()
const deviceKey = 'civil-site-device-id'
export function getOfflineDeviceId() {
  let value = localStorage.getItem(deviceKey)
  if (!value) { value = crypto.randomUUID(); localStorage.setItem(deviceKey, value) }
  return value
}
export const offlineReports = {
  save: async (report: ReportDocument) => database.savedReports.put({ id: report.id, savedAt: new Date().toISOString(), report }),
  remove: async (id: string) => database.savedReports.delete(id),
  get: async (id: string) => (await database.savedReports.get(id))?.report,
  list: async () => database.savedReports.orderBy('savedAt').reverse().toArray(),
  clear: async () => { await database.savedReports.clear(); localStorage.removeItem(deviceKey) },
}
