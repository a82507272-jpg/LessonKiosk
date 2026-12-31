import * as React from 'react'
import {
  AlertTriangle,
  CheckCircle2,
  Clock,
  Folder,
  FolderOpen,
  HardDrive,
  RefreshCw,
  Upload,
} from 'lucide-react'
import { bridge } from '@/bridge/WebBridgeClient'
import type { PriEtzChaimImportProgress } from '@/bridge/bridgeTypes'
import { useAdminStore } from '@/admin/store/useAdminStore'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import { Progress } from '@/components/ui/progress'
import { formatFullHebrewDate, formatRelativeElapsedHebrew } from '@/components/StatusBar/hebrewDate'
import { formatHebrewSize } from '@/lib/utils'

interface ImportPreview {
  validStudentCount: number
  totalFileCount: number
  totalBytes: number
  missingIdFolders: string[]
  duplicateIdGroups: Array<{ id: string; folderNames: string[] }>
  emptyFolders: string[]
}

function formatDateTime(iso?: string | null): string {
  if (!iso) return 'טרם בוצע ייבוא'
  const date = new Date(iso)
  if (Number.isNaN(date.getTime())) return 'לא ידוע'
  const { hebrewDate, gregorianFormatted } = formatFullHebrewDate(date)
  const time = date.toLocaleTimeString('he-IL', { hour: '2-digit', minute: '2-digit' })
  return `${hebrewDate} (${gregorianFormatted}), ${time}`
}

function formatMb(bytes: number): string {
  return formatHebrewSize(bytes, 1)
}

export function PriEtzChaimImportPane() {
  const { drives, isImporting, setIsImporting } = useAdminStore()

  const [status, setStatus] = React.useState<{ hasData: boolean; lastUpdatedUtc: string | null; studentCount: number } | null>(null)
  const [selectedDrive, setSelectedDrive] = React.useState<string>('')
  const [browsePath, setBrowsePath] = React.useState<string>('')
  const [subFolders, setSubFolders] = React.useState<Array<{ name: string; path: string }>>([])
  const [preview, setPreview] = React.useState<ImportPreview | null>(null)
  const [previewError, setPreviewError] = React.useState<string | null>(null)
  const [isLoadingPreview, setIsLoadingPreview] = React.useState<boolean>(false)
  const [importMessage, setImportMessage] = React.useState<{ ok: boolean; text: string } | null>(null)
  const [importProgress, setImportProgress] = React.useState<PriEtzChaimImportProgress | null>(null)
  const [nowMs, setNowMs] = React.useState<number>(() => Date.now())

  React.useEffect(() => {
    const id = setInterval(() => setNowMs(Date.now()), 1000)
    return () => clearInterval(id)
  }, [])

  React.useEffect(() => {
    const onProgress = (p: PriEtzChaimImportProgress) => {
      setImportProgress(p)
    }
    bridge.on('priEtzChaimImportProgress', onProgress)
    return () => {
      bridge.off('priEtzChaimImportProgress', onProgress)
    }
  }, [])

  const loadStatus = React.useCallback(async () => {
    try {
      const s = await bridge.send('priEtzChaimGetStatus')
      setStatus(s)
    } catch {
      setStatus(null)
    }
  }, [])

  const browseUsb = React.useCallback(async (targetPath: string) => {
    try {
      const res = await bridge.send('priEtzChaimBrowseUsb', { path: targetPath })
      setBrowsePath(res.currentPath || targetPath)
      setSubFolders(res.folders || [])
      setPreviewError(null)
    } catch (err) {
      setPreviewError(err instanceof Error ? err.message : 'שגיאה בקריאת כונן ה-USB')
      setSubFolders([])
    }
  }, [])

  React.useEffect(() => {
    void loadStatus()
  }, [loadStatus])

  React.useEffect(() => {
    if (drives.length > 0 && !selectedDrive) {
      const first = drives[0].driveLetter
      setSelectedDrive(first)
      void browseUsb(first)
    } else if (drives.length === 0) {
      setSelectedDrive('')
      setBrowsePath('')
      setSubFolders([])
      setPreview(null)
    }
  }, [drives, selectedDrive, browseUsb])

  const handleGoUp = () => {
    if (!browsePath || !selectedDrive) return
    const normRoot = selectedDrive.replace(/[\\/]+$/, '').toLowerCase()
    const normCur = browsePath.replace(/[\\/]+$/, '')
    if (normCur.toLowerCase() === normRoot) return
    const idx = Math.max(normCur.lastIndexOf('\\'), normCur.lastIndexOf('/'))
    if (idx <= 2) {
      void browseUsb(selectedDrive)
    } else {
      void browseUsb(normCur.substring(0, idx))
    }
  }

  const handlePreview = async () => {
    if (!browsePath) return
    setIsLoadingPreview(true)
    setPreviewError(null)
    setImportMessage(null)
    try {
      const res = await bridge.send('priEtzChaimPreviewImport', { sourceFolderPath: browsePath })
      setPreview(res)
    } catch (err) {
      setPreview(null)
      setPreviewError(err instanceof Error ? err.message : 'שגיאה בסקירת התיקייה')
    } finally {
      setIsLoadingPreview(false)
    }
  }

  const handleImport = async () => {
    if (!browsePath || !preview || preview.validStudentCount === 0) return
    setIsImporting(true)
    setImportMessage(null)
    setImportProgress({
      phase: 'copying',
      processedFiles: 0,
      totalFiles: preview.totalFileCount,
      processedBytes: 0,
      totalBytes: preview.totalBytes,
      currentItem: '',
      percent: 0,
    })
    try {
      const res = await bridge.send('priEtzChaimImportFolder', { sourceFolderPath: browsePath })
      if (res.success) {
        setImportMessage({
          ok: true,
          text: `הייבוא הושלם בהצלחה: הוחלפו ${res.validStudentCount} תיקיות בחורים (${res.totalFileCount} קבצים).`,
        })
        setPreview(null)
        await loadStatus()
      } else {
        setImportMessage({ ok: false, text: res.error || 'הייבוא נכשל.' })
      }
    } catch (err) {
      setImportMessage({
        ok: false,
        text: err instanceof Error ? err.message : 'שגיאה בביצוע הייבוא.',
      })
    } finally {
      setIsImporting(false)
      setImportProgress(null)
    }
  }

  const totalAlerts = preview
    ? preview.missingIdFolders.length + preview.duplicateIdGroups.length + preview.emptyFolders.length
    : 0

  return (
    <div className="space-y-6 max-w-4xl mx-auto w-full" dir="rtl">
      <Card>
        <CardHeader>
          <div className="flex flex-wrap items-center justify-between gap-3">
            <div>
              <CardTitle className="text-xl font-extrabold text-foreground">
                ניהול וייבוא — פרי עץ חיים
              </CardTitle>
              <CardDescription className="text-xs text-muted-foreground mt-1">
                פעולת הייבוא מחליפה לחלוטין את כל התיקיות והקבצים הקיימים בעמדה בתיקייה החדשה שתיבחר מכונן ה-USB.
              </CardDescription>
            </div>
            <div
              data-testid="pec-import-last-updated"
              className="flex items-center gap-2 rounded-xl border border-amber-200 bg-amber-50/90 px-3 py-1.5 text-right"
            >
              <Clock className="h-4 w-4 text-amber-600 shrink-0" />
              <div className="leading-tight">
                <div className="text-xs font-extrabold text-amber-900 tabular-nums">
                  {status?.studentCount ?? 0} תיקיות •{' '}
                  {status?.lastUpdatedUtc
                    ? `עודכן ${formatRelativeElapsedHebrew(status.lastUpdatedUtc, nowMs)}`
                    : 'טרם בוצע ייבוא'}
                </div>
                {status?.lastUpdatedUtc && (
                  <div className="text-[11px] font-medium text-amber-700/90">
                    {formatDateTime(status.lastUpdatedUtc)}
                  </div>
                )}
              </div>
            </div>
          </div>
        </CardHeader>
      </Card>

      <Card>
        <CardHeader>
          <CardTitle className="text-base font-bold flex items-center gap-2">
            <HardDrive className="h-4 w-4 text-primary" />
            1. בחירת תיקייה מתוך כונן USB מחובר
          </CardTitle>
        </CardHeader>
        <CardContent className="space-y-4">
          {drives.length === 0 ? (
            <div className="rounded-xl border border-dashed border-amber-400 bg-amber-50 p-6 text-center text-sm font-semibold text-amber-800">
              חבר כונן USB עם תיקיית &quot;פרי עץ חיים&quot; כדי להתחיל.
            </div>
          ) : (
            <>
              <div className="flex flex-wrap items-center gap-2">
                {drives.map((d) => (
                  <Button
                    key={d.driveLetter}
                    type="button"
                    variant={selectedDrive === d.driveLetter ? 'default' : 'outline'}
                    size="sm"
                    onClick={() => {
                      setSelectedDrive(d.driveLetter)
                      setPreview(null)
                      void browseUsb(d.driveLetter)
                    }}
                  >
                    {d.volumeLabel || d.driveLetter} ({d.driveLetter})
                  </Button>
                ))}
                <Button type="button" variant="outline" size="sm" onClick={handleGoUp}>
                  למעלה
                </Button>
                <Button type="button" variant="ghost" size="sm" onClick={() => void browseUsb(browsePath)}>
                  <RefreshCw className="h-4 w-4" />
                </Button>
              </div>

              <div className="rounded-lg bg-muted/40 border border-border px-3 py-2 text-xs font-mono" dir="ltr">
                {browsePath}
              </div>

              <div className="max-h-56 overflow-y-auto rounded-xl border border-border divide-y divide-border bg-card">
                {subFolders.length === 0 ? (
                  <div className="p-4 text-center text-xs text-muted-foreground">
                    אין תתי-תיקיות נוספות כאן. ניתן לסקור את התיקייה הנוכחית.
                  </div>
                ) : (
                  subFolders.map((f) => (
                    <button
                      key={f.path}
                      type="button"
                      onClick={() => {
                        setPreview(null)
                        void browseUsb(f.path)
                      }}
                      className="flex w-full items-center gap-2.5 px-3 py-2.5 text-right text-sm hover:bg-muted/60 transition-colors"
                    >
                      <Folder className="h-4 w-4 text-amber-500 shrink-0" />
                      <span className="truncate font-medium">{f.name}</span>
                    </button>
                  ))
                )}
              </div>

              <div className="flex justify-end">
                <Button
                  type="button"
                  onClick={handlePreview}
                  disabled={!browsePath || isLoadingPreview || isImporting}
                  className="gap-2"
                >
                  <FolderOpen className="h-4 w-4" />
                  <span>{isLoadingPreview ? 'סוקר תיקייה...' : 'סקור תיקייה לפני החלפה'}</span>
                </Button>
              </div>
            </>
          )}

          {previewError && (
            <div className="rounded-xl border border-destructive/40 bg-destructive/10 p-3 text-sm font-semibold text-destructive">
              {previewError}
            </div>
          )}
        </CardContent>
      </Card>

      {preview && (
        <Card>
          <CardHeader>
            <CardTitle className="text-base font-bold flex items-center justify-between gap-2">
              <span>2. סיכום והתראות לפני החלפה מלאה</span>
              {totalAlerts > 0 ? (
                <Badge variant="destructive">{totalAlerts} התראות</Badge>
              ) : (
                <Badge variant="secondary">תקין ללא התראות</Badge>
              )}
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="grid grid-cols-3 gap-3 text-center">
              <div className="rounded-xl border border-border bg-muted/20 p-3">
                <div className="text-2xl font-extrabold text-foreground">{preview.validStudentCount}</div>
                <div className="text-xs text-muted-foreground">תיקיות בחורים תקינות</div>
              </div>
              <div className="rounded-xl border border-border bg-muted/20 p-3">
                <div className="text-2xl font-extrabold text-foreground">{preview.totalFileCount}</div>
                <div className="text-xs text-muted-foreground">קובצי Word / PDF</div>
              </div>
              <div className="rounded-xl border border-border bg-muted/20 p-3">
                <div className="text-2xl font-extrabold text-foreground">{formatMb(preview.totalBytes)}</div>
                <div className="text-xs text-muted-foreground">גודל כולל</div>
              </div>
            </div>

            {totalAlerts > 0 && (
              <div className="max-h-64 overflow-y-auto rounded-xl border border-amber-300 bg-amber-50/70 p-4 space-y-3 text-xs">
                {preview.missingIdFolders.length > 0 && (
                  <div>
                    <div className="font-bold text-amber-900 flex items-center gap-1.5 mb-1">
                      <AlertTriangle className="h-3.5 w-3.5" />
                      תיקיות ללא ת.ז. / דרכון מזוהה ({preview.missingIdFolders.length})
                    </div>
                    <ul className="list-disc pr-5 text-amber-800 space-y-0.5">
                      {preview.missingIdFolders.map((name) => (
                        <li key={name}>{name}</li>
                      ))}
                    </ul>
                  </div>
                )}

                {preview.duplicateIdGroups.length > 0 && (
                  <div>
                    <div className="font-bold text-rose-900 flex items-center gap-1.5 mb-1">
                      <AlertTriangle className="h-3.5 w-3.5" />
                      כפילויות מזהה ({preview.duplicateIdGroups.length})
                    </div>
                    <ul className="list-disc pr-5 text-rose-800 space-y-0.5">
                      {preview.duplicateIdGroups.map((g) => (
                        <li key={g.id}>
                          <span className="font-mono" dir="ltr">{g.id}</span>: {g.folderNames.join(' | ')}
                        </li>
                      ))}
                    </ul>
                  </div>
                )}

                {preview.emptyFolders.length > 0 && (
                  <div>
                    <div className="font-bold text-slate-800 mb-1">
                      תיקיות ריקות ממסמכים נתמכים ({preview.emptyFolders.length})
                    </div>
                    <ul className="list-disc pr-5 text-slate-700 space-y-0.5">
                      {preview.emptyFolders.map((name) => (
                        <li key={name}>{name}</li>
                      ))}
                    </ul>
                  </div>
                )}
              </div>
            )}

            {preview.validStudentCount === 0 && (
              <div className="rounded-xl border border-destructive/40 bg-destructive/10 p-3 text-sm font-semibold text-destructive">
                לא נמצאו תיקיות בחורים תקינות. ההחלפה חסומה כדי להגן על המאגר הקיים.
              </div>
            )}

            <div className="flex items-center justify-end gap-3 pt-2">
              <Button
                type="button"
                variant="outline"
                onClick={() => setPreview(null)}
                disabled={isImporting}
              >
                ביטול
              </Button>
              <Button
                type="button"
                onClick={handleImport}
                disabled={preview.validStudentCount === 0 || isImporting}
                className="bg-amber-600 hover:bg-amber-700 text-white font-bold gap-2"
              >
                <Upload className="h-4 w-4" />
                <span>{isImporting ? 'מייבא ומחליף מאגר...' : 'בצע החלפה מלאה של המאגר'}</span>
              </Button>
            </div>
          </CardContent>
        </Card>
      )}

      {isImporting && importProgress && (
        <Card data-testid="pec-import-progress">
          <CardContent className="p-4 space-y-2.5">
            <div className="flex items-center justify-between gap-2 text-sm font-bold">
              <span>
                {importProgress.phase === 'deleting'
                  ? 'מוחק קבצים ישנים...'
                  : importProgress.phase === 'swapping'
                    ? 'מחליף מאגר...'
                    : importProgress.phase === 'completed'
                      ? 'הייבוא הושלם'
                      : 'מעתיק קבצים חדשים...'}
              </span>
              <span className="tabular-nums text-primary">{importProgress.percent}%</span>
            </div>
            <Progress value={importProgress.percent} className="h-3" />
            <div className="flex flex-wrap items-center justify-between gap-2 text-xs text-muted-foreground">
              <span className="tabular-nums">
                {importProgress.phase === 'swapping'
                  ? 'מבצע החלפה אטומית...'
                  : `${importProgress.processedFiles} מתוך ${importProgress.totalFiles} קבצים`}
                {importProgress.phase === 'copying' && importProgress.totalBytes > 0
                  ? ` (${formatMb(importProgress.processedBytes)} / ${formatMb(importProgress.totalBytes)})`
                  : ''}
              </span>
              {importProgress.currentItem && (
                <span className="truncate max-w-xs" title={importProgress.currentItem}>
                  {importProgress.currentItem}
                </span>
              )}
            </div>
          </CardContent>
        </Card>
      )}

      {importMessage && (
        <div
          className={`flex items-center gap-2 rounded-xl border p-4 text-sm font-semibold ${
            importMessage.ok
              ? 'border-emerald-300 bg-emerald-50 text-emerald-800'
              : 'border-destructive/40 bg-destructive/10 text-destructive'
          }`}
        >
          {importMessage.ok ? <CheckCircle2 className="h-5 w-5 shrink-0" /> : <AlertTriangle className="h-5 w-5 shrink-0" />}
          <span>{importMessage.text}</span>
        </div>
      )}
    </div>
  )
}
