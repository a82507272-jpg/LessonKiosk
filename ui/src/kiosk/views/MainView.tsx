import * as React from 'react'
import { useKioskStore } from '@/kiosk/store/useKioskStore'
import { bridge } from '@/bridge/WebBridgeClient'
import type { LessonFile, FolderSearchResult } from '@/bridge/bridgeTypes'
import { Button } from '@/components/ui/button'
import { Input } from '@/components/ui/input'
import { Card, CardContent } from '@/components/ui/card'
import {
  Search,
  FolderDown,
  UploadCloud,
  FileText,
  HardDrive,
  Folder,
  FileAudio,
  X,
  ArrowRight,
} from 'lucide-react'
import { formatDriveOptionLabel, localizeSizeUnits } from '@/lib/utils'
import { PriEtzChaimLastUpdated } from '@/kiosk/components/PriEtzChaimLastUpdated'

export interface MainViewProps {
  onRequestTrigger?: () => void
  onPriEtzChaimTrigger?: () => void
  onAdminTrigger?: () => void
}

export const MainView: React.FC<MainViewProps> = ({
  onRequestTrigger,
  onPriEtzChaimTrigger,
  onAdminTrigger,
}) => {
  const {
    connectedDrives,
    selectedDrive,
    setSelectedDrive,
    switchView,
    appConfig,
    priEtzChaimLastUpdatedUtc,
    setSelectedItems,
  } = useKioskStore()

  // Multi-tap detector on crest for admin entry (5 taps within 2.5 seconds)
  const crestTapRef = React.useRef<{ count: number; lastTime: number }>({ count: 0, lastTime: 0 })
  const handleCrestTap = React.useCallback(() => {
    const now = Date.now()
    if (now - crestTapRef.current.lastTime > 2500) {
      crestTapRef.current = { count: 1, lastTime: now }
    } else {
      crestTapRef.current.count += 1
      crestTapRef.current.lastTime = now
      if (crestTapRef.current.count >= 5) {
        crestTapRef.current = { count: 0, lastTime: 0 }
        onAdminTrigger?.()
      }
    }
  }, [onAdminTrigger])

  // Search State
  const [searchQuery, setSearchQuery] = React.useState<string>('')
  const [isSearching, setIsSearching] = React.useState<boolean>(false)
  const [searchResults, setSearchResults] = React.useState<{
    folders: FolderSearchResult[]
    files: LessonFile[]
  } | null>(null)
  const [searchMessage, setSearchMessage] = React.useState<string | null>(null)

  const handleSearchSubmit = async (e?: React.FormEvent) => {
    e?.preventDefault()
    const query = searchQuery.trim()

    if (!query) {
      setSearchResults(null)
      setSearchMessage(null)
      return
    }

    if (query.length < 4) {
      setSearchResults(null)
      setSearchMessage('יש להזין לפחות 4 אותיות לחיפוש שיעורים')
      return
    }

    setIsSearching(true)
    setSearchMessage(null)

    try {
      const res = await bridge.send('searchFolderTree', { query })
      if (res) {
        setSearchResults({
          folders: res.folders || [],
          files: res.files || [],
        })
      }
    } catch (err) {
      console.error('Error during search:', err)
      setSearchMessage('אירעה שגיאה בביצוע החיפוש')
    } finally {
      setIsSearching(false)
    }
  }

  const handleClearSearch = () => {
    setSearchQuery('')
    setSearchResults(null)
    setSearchMessage(null)
  }

  const handleSelectFolder = (folder: FolderSearchResult) => {
    handleClearSearch()
    switchView('copy', folder.relativePath)
  }

  const handleSelectFile = (file: LessonFile) => {
    handleClearSearch()
    // Select this file and navigate to its parent folder
    const norm = (file.relativePath || '').replace(/\\/g, '/')
    const lastSlash = norm.lastIndexOf('/')
    const parentFolder = lastSlash >= 0 ? norm.substring(0, lastSlash) : ''

    const paths = new Set<string>([file.fullPath, file.relativePath].filter(Boolean) as string[])
    const filesMap = new Map<string, LessonFile>([[file.fullPath || file.relativePath, file]])
    setSelectedItems(paths, filesMap)

    switchView('copy', parentFolder)
  }

  const studioName = appConfig?.studioName || "שמעתא - מאגר השיעורים"
  const copyBtnText = appConfig?.copyButtonText || 'בחירת שיעורים והעתקה ל-USB'
  const reqBtnText = appConfig?.requestButtonText || 'הגשת שיעור חדש מעמדתך'

  return (
    <div id="view-main" className="flex-1 flex flex-col p-4 sm:p-8 bg-slate-50 select-none overflow-y-auto relative">
      {/* Hidden secret trigger areas in corners */}
      {onAdminTrigger && (
        <>
          <button
            type="button"
            id="admin-secret-trigger-main-right"
            onClick={onAdminTrigger}
            onDoubleClick={onAdminTrigger}
            className="opacity-0 absolute top-0 right-0 w-20 h-20 z-50 cursor-pointer"
            aria-label="כניסת מנהל נסתרת"
          />
          <button
            type="button"
            id="admin-secret-trigger-main-left"
            onClick={onAdminTrigger}
            onDoubleClick={onAdminTrigger}
            className="opacity-0 absolute top-0 left-0 w-20 h-20 z-50 cursor-pointer"
            aria-label="כניסת מנהל נסתרת שמאל"
          />
        </>
      )}

      {/* Top Header */}
      <header className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 mb-4 sm:mb-6">
        <div className="flex items-center gap-3">
          <img
            src="/assets/crest.png"
            alt="שמעתא"
            onClick={handleCrestTap}
            className="w-9 h-9 sm:w-10 sm:h-10 object-contain drop-shadow-xs cursor-pointer"
            onError={(e) => {
              e.currentTarget.style.display = 'none'
            }}
          />
          <div>
            <h1 className="text-xl sm:text-2xl font-black text-slate-900 tracking-tight">
              {studioName}
            </h1>
            <p className="text-xs sm:text-sm text-slate-500 font-medium mt-0.5">
              בחר את הפעולה הרצויה או חפש שיעור ישירות
            </p>
          </div>
        </div>

        {/* USB Indicator & Drive Selector */}
        {selectedDrive && (
          <div className="flex items-center gap-2 bg-white border border-slate-200 px-3 py-1.5 sm:px-3.5 sm:py-2 rounded-xl shadow-xs self-start sm:self-auto">
            <HardDrive className="w-4 h-4 sm:w-5 sm:h-5 text-emerald-600 shrink-0" />
            <div className="text-right">
              <span className="text-xs font-bold text-slate-800 block leading-tight truncate max-w-[150px] sm:max-w-[200px]">
                {selectedDrive.volumeLabel || selectedDrive.displayName || selectedDrive.driveLetter}
              </span>
              <span className="text-[10px] sm:text-[11px] text-slate-400 font-medium block">
                פנוי: {localizeSizeUnits(selectedDrive.formattedAvailableSpace || '0 מ"ב')}
              </span>
            </div>

            {connectedDrives.length > 1 && (
              <select
                aria-label="בחר כונן USB"
                value={selectedDrive.driveLetter}
                onChange={(e) => {
                  const target = connectedDrives.find((d) => d.driveLetter === e.target.value)
                  if (target) setSelectedDrive(target)
                }}
                className="mr-2 text-xs border border-slate-200 rounded-lg p-1 bg-slate-50 max-w-[130px] truncate"
              >
                {connectedDrives.map((d) => (
                  <option key={d.driveLetter} value={d.driveLetter}>
                    {formatDriveOptionLabel(d)}
                  </option>
                ))}
              </select>
            )}
          </div>
        )}
      </header>

      {/* Global Search Bar */}
      <div className="relative max-w-2xl w-full mx-auto mb-4 sm:mb-8">
        <form onSubmit={handleSearchSubmit} className="relative flex items-center">
          <Input
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder="חפש שיעור, נושא או מרצה (לפחות 4 תווים)..."
            className="h-12 sm:h-14 pr-10 sm:pr-12 pl-20 sm:pl-24 text-sm sm:text-base bg-white border-2 border-slate-200 focus:border-primary rounded-2xl shadow-xs"
          />
          <Search className="w-5 h-5 sm:w-6 sm:h-6 text-slate-400 absolute right-3.5 sm:right-4 pointer-events-none" />

          <div className="absolute left-2 flex items-center gap-1">
            {searchQuery && (
              <button
                type="button"
                onClick={handleClearSearch}
                className="p-1.5 sm:p-2 text-slate-400 hover:text-slate-600"
              >
                <X className="w-4 h-4 sm:w-5 sm:h-5" />
              </button>
            )}

            <Button
              type="submit"
              disabled={isSearching}
              className="h-8 sm:h-10 px-3 sm:px-4 rounded-xl bg-primary hover:bg-primary/90 text-white font-semibold text-xs sm:text-sm"
            >
              {isSearching ? 'מחפש...' : 'חיפוש'}
            </Button>
          </div>
        </form>

        {/* Search Results Dropdown Panel */}
        {(searchResults || searchMessage) && (
          <div className="absolute top-14 sm:top-16 right-0 left-0 bg-white border border-slate-200 rounded-2xl shadow-2xl p-4 z-50 max-h-96 overflow-y-auto">
            {searchMessage && (
              <div className="p-4 text-center text-sm font-semibold text-amber-700 bg-amber-50 rounded-xl">
                {searchMessage}
              </div>
            )}

            {searchResults && (
              <div className="space-y-4">
                <div className="flex justify-between items-center pb-2 border-b border-slate-100 text-xs font-bold text-slate-500">
                  <span>
                    נמצאו {searchResults.folders.length} תיקיות ו-{searchResults.files.length} שיעורים
                  </span>
                  <button
                    type="button"
                    onClick={handleClearSearch}
                    className="text-primary hover:underline"
                  >
                    סגור
                  </button>
                </div>

                {searchResults.folders.length === 0 && searchResults.files.length === 0 && (
                  <p className="text-center py-6 text-slate-400 text-sm">
                    לא נמצאו תוצאות עבור &quot;{searchQuery}&quot;
                  </p>
                )}

                {/* Folder Results */}
                {searchResults.folders.length > 0 && (
                  <div className="space-y-1">
                    <p className="text-xs font-bold text-slate-400 mb-1">תיקיות:</p>
                    {searchResults.folders.map((folder) => (
                      <div
                        key={folder.relativePath}
                        onClick={() => handleSelectFolder(folder)}
                        className="flex items-center justify-between p-3 rounded-xl hover:bg-blue-50/60 cursor-pointer border border-transparent hover:border-blue-200 transition-colors"
                      >
                        <div className="flex items-center gap-2.5">
                          <Folder className="w-5 h-5 text-amber-500" />
                          <span className="font-bold text-slate-800 text-sm">
                            {folder.name}
                          </span>
                        </div>
                        <span className="text-xs font-semibold text-primary flex items-center gap-1">
                          פתח תיקייה <ArrowRight className="w-3.5 h-3.5" />
                        </span>
                      </div>
                    ))}
                  </div>
                )}

                {/* File Results */}
                {searchResults.files.length > 0 && (
                  <div className="space-y-1">
                    <p className="text-xs font-bold text-slate-400 mb-1">שיעורים:</p>
                    {searchResults.files.map((file) => (
                      <div
                        key={file.fullPath}
                        onClick={() => handleSelectFile(file)}
                        className="flex items-center justify-between p-3 rounded-xl hover:bg-slate-50 cursor-pointer border border-transparent hover:border-slate-200 transition-colors"
                      >
                        <div className="flex items-center gap-2.5">
                          <FileAudio className="w-5 h-5 text-primary" />
                          <div>
                            <span className="font-semibold text-slate-800 text-sm block">
                              {file.fileName}
                            </span>
                            <span className="text-xs text-slate-400">
                              {file.formattedDuration || '--'} | {localizeSizeUnits(file.formattedSize || '')}
                            </span>
                          </div>
                        </div>
                        <span className="text-xs font-semibold text-emerald-600 bg-emerald-50 px-2.5 py-1 rounded-lg">
                          בחר להעתקה ✓
                        </span>
                      </div>
                    ))}
                  </div>
                )}
              </div>
            )}
          </div>
        )}
      </div>

      {/* 3 Primary Action Cards */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-4 sm:gap-6 max-w-6xl w-full mx-auto my-auto">
        {/* Card 1: Copy Lessons */}
        <Card
          id="card-action-copy"
          onClick={() => switchView('copy')}
          className="cursor-pointer border-2 border-slate-200/80 hover:border-primary shadow-md hover:shadow-xl transition-all rounded-3xl p-4 sm:p-6 bg-white group select-none flex flex-col justify-between min-h-[180px] sm:min-h-[220px]"
        >
          <CardContent className="p-0 space-y-3 sm:space-y-4">
            <div className="w-12 h-12 sm:w-16 sm:h-16 rounded-2xl bg-blue-50 text-primary flex items-center justify-center group-hover:scale-105 group-hover:bg-primary group-hover:text-white transition-all shadow-md">
              <FolderDown className="w-7 h-7 sm:w-9 sm:h-9" />
            </div>

            <div>
              <h2 className="text-xl sm:text-2xl font-bold text-slate-900 group-hover:text-primary transition-colors">
                {copyBtnText}
              </h2>
              <p className="text-xs sm:text-sm text-slate-500 font-medium mt-1 leading-relaxed">
                דפדף במאגר השיעורים לפי נושאים, סדרות ומרצים, ובחר שיעורים להעתקה מהירה לכונן שלך
              </p>
            </div>
          </CardContent>

          <div className="pt-3 sm:pt-4 flex items-center justify-end text-xs sm:text-sm font-bold text-primary gap-1">
            <span>כניסה לסייר השיעורים</span>
            <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" />
          </div>
        </Card>

        {/* Card 2: Submit Lesson Request */}
        <Card
          id="card-action-request"
          onClick={() => {
            if (onRequestTrigger) {
              onRequestTrigger()
            } else {
              switchView('request')
            }
          }}
          className="cursor-pointer border-2 border-slate-200/80 hover:border-emerald-600 shadow-md hover:shadow-xl transition-all rounded-3xl p-4 sm:p-6 bg-white group select-none flex flex-col justify-between min-h-[180px] sm:min-h-[220px]"
        >
          <CardContent className="p-0 space-y-3 sm:space-y-4">
            <div className="w-12 h-12 sm:w-16 sm:h-16 rounded-2xl bg-emerald-50 text-emerald-600 flex items-center justify-center group-hover:scale-105 group-hover:bg-emerald-600 group-hover:text-white transition-all shadow-md">
              <UploadCloud className="w-7 h-7 sm:w-9 sm:h-9" />
            </div>

            <div>
              <h2 className="text-xl sm:text-2xl font-bold text-slate-900 group-hover:text-emerald-700 transition-colors">
                {reqBtnText}
              </h2>
              <p className="text-xs sm:text-sm text-slate-500 font-medium mt-1 leading-relaxed">
                יש לך שיעור מוקלט בכונן ה-USB? הגש אותו בקלות למאגר המרכזי לאישור מנהל המערכת
              </p>
            </div>
          </CardContent>

          <div className="pt-3 sm:pt-4 flex items-center justify-end text-xs sm:text-sm font-bold text-emerald-600 gap-1">
            <span>פתיחת טופס הגשה</span>
            <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" />
          </div>
        </Card>

        {/* Card 3: Pri Etz Chaim */}
        <Card
          id="card-action-pri-etz-chaim"
          onClick={() => onPriEtzChaimTrigger?.()}
          className="cursor-pointer border-2 border-slate-200/80 hover:border-amber-500 shadow-md hover:shadow-xl transition-all rounded-3xl p-4 sm:p-6 bg-white group select-none flex flex-col justify-between min-h-[180px] sm:min-h-[220px]"
        >
          <CardContent className="p-0 space-y-3 sm:space-y-4">
            <div className="w-12 h-12 sm:w-16 sm:h-16 rounded-2xl bg-amber-50 text-amber-600 flex items-center justify-center group-hover:scale-105 group-hover:bg-amber-600 group-hover:text-white transition-all shadow-md">
              <FileText className="w-7 h-7 sm:w-9 sm:h-9" />
            </div>

            <div>
              <h2 className="text-xl sm:text-2xl font-bold text-slate-900 group-hover:text-amber-700 transition-colors">
                פרי עץ חיים
              </h2>
              <p className="text-xs sm:text-sm text-slate-500 font-medium mt-1 leading-relaxed">
                הורדת קובצי Word ו-PDF להגהה לפי מספר ת.ז. או מספר דרכון לתיקייה ייעודית ב-USB
              </p>
              <PriEtzChaimLastUpdated
                lastUpdatedUtc={priEtzChaimLastUpdatedUtc}
                variant="card"
              />
            </div>
          </CardContent>

          <div className="pt-3 sm:pt-4 flex items-center justify-end text-xs sm:text-sm font-bold text-amber-600 gap-1">
            <span>כניסה להורדת מסמכים</span>
            <ArrowRight className="w-4 h-4 group-hover:translate-x-1 transition-transform" />
          </div>
        </Card>
      </div>
    </div>
  )
}
