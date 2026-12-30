import type { FolderNode, LessonFile } from '@/bridge/bridgeTypes'

export type SortField = 'name' | 'duration' | 'size' | 'date'
export type SortDirection = 'asc' | 'desc'

export function sortFolders(
  folders: FolderNode[],
  field: SortField,
  direction: SortDirection
): FolderNode[] {
  return [...folders].sort((a, b) => {
    let cmp = 0
    if (field === 'name') {
      cmp = a.name.localeCompare(b.name, 'he', { numeric: true, sensitivity: 'base' })
    } else {
      // Folders sorted by name as fallback for duration/size/date
      cmp = a.name.localeCompare(b.name, 'he', { numeric: true, sensitivity: 'base' })
    }
    return direction === 'asc' ? cmp : -cmp
  })
}

function parseDurationSeconds(str?: string): number {
  if (!str) return 0
  return str.split(':').reduce((acc, part) => acc * 60 + (parseInt(part, 10) || 0), 0)
}

export function sortFiles(
  files: LessonFile[],
  field: SortField,
  direction: SortDirection
): LessonFile[] {
  return [...files].sort((a, b) => {
    let cmp = 0
    if (field === 'name') {
      cmp = a.fileName.localeCompare(b.fileName, 'he', { numeric: true, sensitivity: 'base' })
    } else if (field === 'size') {
      cmp = (a.sizeBytes || 0) - (b.sizeBytes || 0)
    } else if (field === 'duration') {
      cmp = parseDurationSeconds(a.formattedDuration || a.duration) - parseDurationSeconds(b.formattedDuration || b.duration)
    } else if (field === 'date') {
      const timeA = a.lastModified ? new Date(a.lastModified).getTime() : 0
      const timeB = b.lastModified ? new Date(b.lastModified).getTime() : 0
      cmp = timeA - timeB
    }
    return direction === 'asc' ? cmp : -cmp
  })
}

