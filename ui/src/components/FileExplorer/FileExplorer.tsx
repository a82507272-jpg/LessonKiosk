import * as React from 'react'
import {
  Folder,
  FileAudio,
  FileText,
  Lock,
  ChevronLeft,
  Search,
  X,
  ArrowUpDown,
  ArrowUp,
  ArrowDown,
  Home,
  CheckCheck,
  CornerUpLeft,
  CheckSquare,
} from 'lucide-react'
import { Checkbox } from '@/components/ui/checkbox'
import { Input } from '@/components/ui/input'
import { Badge } from '@/components/ui/badge'
import { cn, formatHebrewSize, localizeSizeUnits } from '@/lib/utils'
import { sortFolders, sortFiles, type SortField, type SortDirection } from './hebrewSort'
import type { FolderNode, LessonFile } from '@/bridge/bridgeTypes'

export interface FileExplorerProps {
  currentPath: string
  folders: FolderNode[]
  files: LessonFile[]
  selectedPaths: Set<string>
  isLoading?: boolean
  unlockedFolders?: Set<string>
  onNavigate: (folderPath: string) => void | Promise<void>
  onSelectionChange: (selectedPaths: Set<string>) => void
  onFolderPasswordRequired?: (folder: FolderNode) => Promise<boolean>
  onFileClick?: (file: LessonFile) => void
  showCheckboxes?: boolean
  hideDurationColumn?: boolean
  errorMessage?: string | null
  className?: string
}

const formatBytes = (bytes?: number) => formatHebrewSize(bytes, 2)

function renderFileIcon(extension?: string) {
  const ext = (extension || '').toLowerCase()
  if (ext === '.pdf') {
    return <FileText className="w-4 h-4 sm:w-5 sm:h-5 text-rose-600 shrink-0" />
  }
  if (ext === '.doc' || ext === '.docx') {
    return <FileText className="w-4 h-4 sm:w-5 sm:h-5 text-blue-600 shrink-0" />
  }
  return <FileAudio className="w-4 h-4 sm:w-5 sm:h-5 text-primary shrink-0" />
}

export function FileExplorer({
  currentPath,
  folders,
  files,
  selectedPaths,
  isLoading = false,
  unlockedFolders = new Set(),
  onNavigate,
  onSelectionChange,
  onFolderPasswordRequired,
  onFileClick,
  showCheckboxes = true,
  hideDurationColumn = false,
  errorMessage = null,
  className = '',
}: FileExplorerProps) {
  const columnCount = (showCheckboxes ? 1 : 0) + (hideDurationColumn ? 3 : 4)
  const [searchQuery, setSearchQuery] = React.useState<string>('')
  const [sortField, setSortField] = React.useState<SortField>('name')
  const [sortDirection, setSortDirection] = React.useState<SortDirection>('asc')

  // Reset search filter on folder change
  React.useEffect(() => {
    setSearchQuery('')
  }, [currentPath])

  // Filter items by search query
  const filteredFolders = React.useMemo(() => {
    if (!searchQuery.trim()) return folders
    const q = searchQuery.toLowerCase()
    return folders.filter((f) => f.name.toLowerCase().includes(q))
  }, [folders, searchQuery])

  const filteredFiles = React.useMemo(() => {
    if (!searchQuery.trim()) return files
    const q = searchQuery.toLowerCase()
    return files.filter((f) => f.fileName.toLowerCase().includes(q))
  }, [files, searchQuery])

  // Sort items
  const sortedFolders = React.useMemo(
    () => sortFolders(filteredFolders, sortField, sortDirection),
    [filteredFolders, sortField, sortDirection]
  )

  const sortedFiles = React.useMemo(
    () => sortFiles(filteredFiles, sortField, sortDirection),
    [filteredFiles, sortField, sortDirection]
  )

  // Breadcrumbs parsing
  const breadcrumbs = React.useMemo(() => {
    const clean = currentPath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
    if (!clean) return []
    const parts = clean.split('/')
    return parts.map((part, index) => ({
      name: part,
      path: parts.slice(0, index + 1).join('/'),
    }))
  }, [currentPath])

  // Handle Sort column click
  const handleSort = (field: SortField) => {
    if (sortField === field) {
      setSortDirection((prev) => (prev === 'asc' ? 'desc' : 'asc'))
    } else {
      setSortField(field)
      setSortDirection('asc')
    }
  }

  // Handle folder row click
  const handleFolderClick = async (folder: FolderNode) => {
    const normPath = (folder.relativePath || folder.name).replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
    const isLocked = folder.isPasswordProtected && !unlockedFolders.has(normPath)

    if (isLocked && onFolderPasswordRequired) {
      const allowed = await onFolderPasswordRequired(folder)
      if (!allowed) return
    }

    onNavigate(folder.relativePath)
  }

  // Toggle selection for a single path
  const toggleItemSelection = (path: string) => {
    const next = new Set(selectedPaths)
    if (next.has(path)) {
      next.delete(path)
    } else {
      next.add(path)
    }
    onSelectionChange(next)
  }

  // Toggle all visible items
  const allVisiblePaths = React.useMemo(() => {
    const paths: string[] = []
    sortedFolders.forEach((f) => paths.push(f.relativePath))
    sortedFiles.forEach((f) => paths.push(f.relativePath))
    return paths
  }, [sortedFolders, sortedFiles])

  const isAllSelected =
    allVisiblePaths.length > 0 &&
    allVisiblePaths.every((path) => selectedPaths.has(path))

  const handleToggleSelectAll = () => {
    const next = new Set(selectedPaths)
    if (isAllSelected) {
      allVisiblePaths.forEach((path) => next.delete(path))
    } else {
      allVisiblePaths.forEach((path) => next.add(path))
    }
    onSelectionChange(next)
  }

  // Total selected count & size calculation
  const totalSelectedCount = selectedPaths.size

  const totalSelectedBytes = React.useMemo(() => {
    let bytes = 0
    files.forEach((f) => {
      if (selectedPaths.has(f.relativePath) || (f.fullPath && selectedPaths.has(f.fullPath))) {
        bytes += f.sizeBytes || 0
      }
    })
    return bytes
  }, [files, selectedPaths])

  const renderSortIcon = (field: SortField) => {
    if (sortField !== field) {
      return <ArrowUpDown className="w-3.5 h-3.5 text-slate-400 opacity-60" />
    }
    return sortDirection === 'asc' ? (
      <ArrowUp className="w-3.5 h-3.5 text-primary" />
    ) : (
      <ArrowDown className="w-3.5 h-3.5 text-primary" />
    )
  }

  return (
    <div
      className={`flex flex-col h-full w-full bg-white border border-slate-200 rounded-2xl shadow-sm overflow-hidden select-none ${className}`}
      data-testid="file-explorer"
    >
      {/* Top Toolbar: Breadcrumbs & Search */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2.5 p-2.5 sm:p-3 bg-slate-50 border-b border-slate-200 min-w-0">
        {/* Breadcrumbs Navigation with Up button */}
        <div className="flex items-center gap-1.5 sm:gap-2 overflow-x-auto no-scrollbar py-1 min-w-0 flex-1">
          {breadcrumbs.length > 0 && (
            <button
              type="button"
              onClick={() =>
                onNavigate(breadcrumbs.length > 1 ? breadcrumbs[breadcrumbs.length - 2].path : '')
              }
              className="flex items-center gap-1 px-2.5 py-1.5 rounded-lg border border-slate-300 bg-white hover:bg-slate-100 text-slate-700 text-xs font-bold shrink-0 transition-colors shadow-2xs cursor-pointer active:scale-95"
              title="חזרה אחורה (עליה רמה אחת)"
            >
              <CornerUpLeft className="w-3.5 h-3.5 text-primary shrink-0" />
              <span>אחורה</span>
            </button>
          )}

          <nav
            aria-label="ניווט נתיב תיקיות"
            className="flex items-center gap-1 sm:gap-1.5 text-xs sm:text-sm font-semibold min-w-0 whitespace-nowrap"
          >
            <button
              type="button"
              onClick={() => onNavigate('')}
              className={`flex items-center gap-1 px-2.5 sm:px-3 py-1.5 rounded-lg transition-all shrink-0 active:scale-95 cursor-pointer ${
                breadcrumbs.length === 0
                  ? 'bg-primary text-white shadow-sm'
                  : 'text-slate-600 hover:text-slate-900 hover:bg-slate-200/60'
              }`}
            >
              <Home className="w-3.5 h-3.5 sm:w-4 sm:h-4" />
              <span>ראשי</span>
            </button>

            {breadcrumbs.map((crumb, idx) => {
              const isLast = idx === breadcrumbs.length - 1
              return (
                <React.Fragment key={crumb.path}>
                  <ChevronLeft className="w-3.5 h-3.5 text-slate-400 shrink-0" />
                  <button
                    type="button"
                    onClick={() => onNavigate(crumb.path)}
                    className={`px-2.5 sm:px-3 py-1.5 rounded-lg whitespace-nowrap transition-all shrink-0 active:scale-95 cursor-pointer ${
                      isLast
                        ? 'bg-primary text-white shadow-sm font-bold'
                        : 'text-slate-600 hover:text-slate-900 hover:bg-slate-200/60'
                    }`}
                  >
                    {crumb.name}
                  </button>
                </React.Fragment>
              )
            })}
          </nav>
        </div>

        {/* Search Input Box */}
        <div className="relative w-full sm:w-64 shrink-0">
          <Search className="absolute right-3 top-3 h-4 w-4 text-slate-400 pointer-events-none" />
          <Input
            type="text"
            placeholder="סינון בתיקייה זו..."
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            className="pr-9 pl-8 h-9 sm:h-10 bg-white border-slate-300 text-slate-900 text-xs sm:text-sm focus-visible:ring-primary shadow-2xs"
            data-keyboard="he"
          />
          {searchQuery && (
            <button
              type="button"
              onClick={() => setSearchQuery('')}
              className="absolute left-2 top-2 p-1 rounded-md text-slate-400 hover:text-slate-700 hover:bg-slate-100"
              title="נקה סינון"
            >
              <X className="w-3.5 h-3.5" />
            </button>
          )}
        </div>
      </div>

      {/* Main Files & Folders Table */}
      <div className="flex-1 overflow-auto">
        <table className="w-full text-right text-sm border-collapse table-fixed" data-testid="explorer-table">
          <thead className="sticky top-0 z-10 bg-slate-100/90 backdrop-blur border-b border-slate-200 text-slate-700 text-xs font-bold uppercase tracking-wider">
            <tr>
              {/* Select All / Deselect All Button */}
              {showCheckboxes && (
                <th className="w-28 sm:w-32 px-2 sm:px-3 py-2 text-center">
                  <button
                    type="button"
                    onClick={handleToggleSelectAll}
                    disabled={allVisiblePaths.length === 0}
                    aria-label={isAllSelected ? 'בטל בחירה' : 'בחר הכל'}
                    data-testid="select-all-checkbox"
                    className={cn(
                      'inline-flex items-center justify-center gap-1.5 px-2.5 sm:px-3 py-1.5 rounded-xl border text-xs font-bold transition-all shadow-2xs active:scale-95 cursor-pointer select-none',
                      isAllSelected
                        ? 'bg-primary text-primary-foreground border-primary shadow-xs'
                        : 'bg-white text-slate-700 border-slate-300 hover:bg-slate-50 hover:border-slate-400',
                      allVisiblePaths.length === 0 && 'opacity-50 cursor-not-allowed'
                    )}
                  >
                    <CheckSquare className="w-3.5 h-3.5 shrink-0" />
                    <span>{isAllSelected ? 'בטל בחירה' : 'בחר הכל'}</span>
                  </button>
                </th>
              )}

              {/* Name Column */}
              <th
                onClick={() => handleSort('name')}
                className="px-3 sm:px-4 py-3 cursor-pointer hover:text-primary transition-colors"
              >
                <div className="flex items-center gap-1.5">
                  <span>שם</span>
                  {renderSortIcon('name')}
                </div>
              </th>

              {/* Duration Column (Hidden on mobile or when hideDurationColumn is set) */}
              {!hideDurationColumn && (
                <th
                  onClick={() => handleSort('duration')}
                  className="hidden sm:table-cell w-20 sm:w-24 px-2 sm:px-3 py-3 cursor-pointer hover:text-primary transition-colors shrink-0"
                >
                  <div className="flex items-center gap-1.5">
                    <span>אורך</span>
                    {renderSortIcon('duration')}
                  </div>
                </th>
              )}

              {/* Size Column */}
              <th
                onClick={() => handleSort('size')}
                className="w-16 sm:w-24 px-2 sm:px-3 py-3 cursor-pointer hover:text-primary transition-colors shrink-0"
              >
                <div className="flex items-center gap-1.5">
                  <span>גודל</span>
                  {renderSortIcon('size')}
                </div>
              </th>

              {/* Date Column (Hidden on mobile/tablet) */}
              <th
                onClick={() => handleSort('date')}
                className="hidden md:table-cell w-24 sm:w-28 px-2 sm:px-3 py-3 cursor-pointer hover:text-primary transition-colors shrink-0"
              >
                <div className="flex items-center gap-1.5">
                  <span>תאריך</span>
                  {renderSortIcon('date')}
                </div>
              </th>
            </tr>
          </thead>

          <tbody className="divide-y divide-slate-100">
            {isLoading ? (
              <tr>
                <td colSpan={columnCount} className="py-16 text-center text-slate-500">
                  <div className="flex flex-col items-center gap-2">
                    <div className="w-6 h-6 border-2 border-primary border-t-transparent rounded-full animate-spin" />
                    <span>טוען קבצים ותיקיות...</span>
                  </div>
                </td>
              </tr>
            ) : errorMessage ? (
              <tr>
                <td colSpan={columnCount} className="py-16 text-center text-rose-500 font-medium">
                  <span>{errorMessage}</span>
                </td>
              </tr>
            ) : sortedFolders.length === 0 && sortedFiles.length === 0 ? (
              <tr>
                <td colSpan={columnCount} className="py-16 text-center text-slate-500">
                  {searchQuery ? (
                    <span>לא נמצאו פריטים התואמים לחיפוש "{searchQuery}"</span>
                  ) : (
                    <span>תיקייה זו ריקה</span>
                  )}
                </td>
              </tr>
            ) : (
              <>
                {/* 1. Folders Rows */}
                {sortedFolders.map((folder) => {
                  const isSelected =
                    selectedPaths.has(folder.relativePath) ||
                    (Boolean(folder.fullPath) && selectedPaths.has(folder.fullPath))
                  const normPath = folder.relativePath.replace(/\\/g, '/').replace(/^\/+|\/+$/g, '')
                  const isLocked = folder.isPasswordProtected && !unlockedFolders.has(normPath)

                  return (
                    <tr
                      key={folder.relativePath}
                      onClick={() => handleFolderClick(folder)}
                      className={`group cursor-pointer transition-colors hover:bg-slate-50 ${
                        isSelected ? 'bg-blue-50/80 font-semibold' : ''
                      }`}
                      data-testid={`folder-row-${folder.name}`}
                    >
                      {/* Checkbox column */}
                      {showCheckboxes && (
                        <td
                          className="w-28 sm:w-32 px-2 sm:px-3 py-2.5 sm:py-3 text-center"
                          onClick={(e) => {
                            e.stopPropagation()
                          }}
                        >
                          <Checkbox
                            checked={isSelected}
                            onCheckedChange={() => toggleItemSelection(folder.relativePath)}
                            aria-label={`בחר תיקייה ${folder.name}`}
                          />
                        </td>
                      )}

                      {/* Folder Name & Icon */}
                      <td className="px-3 sm:px-4 py-2.5 sm:py-3 font-semibold text-slate-900">
                        <div className="flex items-center gap-2 sm:gap-2.5 min-w-0">
                          <Folder className="w-4 h-4 sm:w-5 sm:h-5 text-amber-500 fill-amber-500/20 shrink-0" />
                          <div
                            className="truncate group-hover:text-clip hover:overflow-x-auto no-scrollbar min-w-0"
                            title={folder.name}
                          >
                            <span className="inline-block whitespace-nowrap text-xs sm:text-sm">{folder.name}</span>
                          </div>
                          {isLocked && (
                            <Badge variant="warning" className="gap-1 py-0.5 text-[10px] sm:text-[11px] bg-amber-100 text-amber-800 border-amber-300 shrink-0">
                              <Lock className="w-3 h-3" />
                              <span>מוגן</span>
                            </Badge>
                          )}
                        </div>
                      </td>

                      {/* Duration: Folders do not display duration */}
                      {!hideDurationColumn && (
                        <td className="hidden sm:table-cell w-20 sm:w-24 px-2 sm:px-3 py-2.5 sm:py-3 text-slate-400 text-xs">--</td>
                      )}

                      {/* Size: from background index for unprotected folders only; protected or not yet indexed shown as -- */}
                      <td className="w-16 sm:w-24 px-2 sm:px-3 py-2.5 sm:py-3 text-slate-600 text-xs">
                        {!isLocked && folder.indexedSizeBytes != null && folder.indexedSizeBytes >= 0
                          ? formatBytes(folder.indexedSizeBytes)
                          : '--'}
                      </td>

                      {/* Date */}
                      <td className="hidden md:table-cell w-24 sm:w-28 px-2 sm:px-3 py-2.5 sm:py-3 text-slate-400 text-xs">--</td>
                    </tr>
                  )
                })}

                {/* 2. Files Rows */}
                {sortedFiles.map((file) => {
                  const isSelected =
                    selectedPaths.has(file.relativePath) ||
                    (Boolean(file.fullPath) && selectedPaths.has(file.fullPath))

                  return (
                    <tr
                      key={file.relativePath}
                      onClick={() => {
                        if (onFileClick) {
                          onFileClick(file)
                        } else {
                          toggleItemSelection(file.relativePath)
                        }
                      }}
                      className={`group cursor-pointer transition-colors hover:bg-slate-50 ${
                        isSelected ? 'bg-blue-50/80 font-medium' : ''
                      }`}
                      data-testid={`file-row-${file.fileName}`}
                    >
                      {/* Checkbox column */}
                      {showCheckboxes && (
                        <td
                          className="w-28 sm:w-32 px-2 sm:px-3 py-2.5 sm:py-3 text-center"
                          onClick={(e) => {
                            e.stopPropagation()
                          }}
                        >
                          <Checkbox
                            checked={isSelected}
                            onCheckedChange={() => toggleItemSelection(file.relativePath)}
                            aria-label={`בחר קובץ ${file.fileName}`}
                          />
                        </td>
                      )}

                      {/* File Name & Icon */}
                      <td className="px-3 sm:px-4 py-2 sm:py-3 text-slate-800">
                        <div className="flex items-center gap-2 sm:gap-2.5 min-w-0">
                          {renderFileIcon(file.fileExtension)}
                          <div
                            className="truncate group-hover:text-clip hover:overflow-x-auto no-scrollbar min-w-0"
                            title={file.fileName}
                          >
                            <span className="inline-block whitespace-nowrap text-xs sm:text-sm font-medium">{file.fileName}</span>
                            {/* Mobile subtitle with duration if duration column is hidden */}
                            {!hideDurationColumn && file.formattedDuration && file.formattedDuration !== '--' && (
                              <span className="sm:hidden block text-[10px] text-slate-400 font-mono leading-none mt-0.5">
                                {file.formattedDuration}
                              </span>
                            )}
                          </div>
                        </div>
                      </td>

                      {/* Duration */}
                      {!hideDurationColumn && (
                        <td className="hidden sm:table-cell w-20 sm:w-24 px-2 sm:px-3 py-2.5 sm:py-3 text-slate-600 font-mono text-xs">
                          {file.formattedDuration || '--'}
                        </td>
                      )}

                      {/* Size */}
                      <td className="w-16 sm:w-24 px-2 sm:px-3 py-2.5 sm:py-3 text-slate-600 text-xs">
                        {file.formattedSize ? localizeSizeUnits(file.formattedSize) : formatBytes(file.sizeBytes)}
                      </td>

                      {/* Date */}
                      <td className="hidden md:table-cell w-24 sm:w-28 px-2 sm:px-3 py-2.5 sm:py-3 text-slate-500 text-xs">
                        {file.lastModified ? file.lastModified.split('T')[0] : '--'}
                      </td>
                    </tr>
                  )
                })}
              </>
            )}
          </tbody>
        </table>
      </div>

      {/* Footer: Selection Summary Bar */}
      <div className="flex items-center justify-between px-4 py-2.5 bg-slate-50 border-t border-slate-200 text-xs text-slate-600">
        {showCheckboxes ? (
          <div className="flex items-center gap-2" data-testid="selection-summary">
            <CheckCheck className="w-4 h-4 text-primary" />
            <span>
              <strong className="text-slate-900 font-bold">{totalSelectedCount}</strong> פריטים נבחרו
            </span>
            {totalSelectedBytes > 0 && (
              <span className="text-slate-500 font-medium">
                ({formatBytes(totalSelectedBytes)})
              </span>
            )}
          </div>
        ) : (
          <div className="text-slate-500 font-medium">
            {files.length > 0 ? 'לחץ על קובץ שמע לבחירתו' : 'דפדף בתיקיות לבחירת שיעור'}
          </div>
        )}

        <div className="text-slate-500">
          סה"כ {folders.length} תיקיות, {files.length} קבצים בתיקייה זו
        </div>
      </div>
    </div>
  )
}
