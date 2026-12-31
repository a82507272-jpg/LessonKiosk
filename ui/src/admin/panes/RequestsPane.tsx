import * as React from 'react'
import {
  Search,
  Play,
  Pause,
  Check,
  Ban,
  FileText,
  Music,
  Inbox,
  RefreshCw,
} from 'lucide-react'
import { Input } from '@/components/ui/input'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import { Card, CardContent } from '@/components/ui/card'
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table'
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog'
import { AdminConfirmDialog } from '@/admin/components/AdminConfirmDialog'
import { useAdminStore } from '@/admin/store/useAdminStore'
import type { PendingRequest } from '@/bridge/bridgeTypes'

export function RequestsPane() {
  const {
    pendingRequests,
    activeAudioRequest,
    playAudio,
    closeAudio,
    approveRequest,
    rejectRequest,
    refreshRequests,
  } = useAdminStore()

  const [searchQuery, setSearchQuery] = React.useState<string>('')
  const [selectedNote, setSelectedNote] = React.useState<PendingRequest | null>(null)
  const [approveTarget, setApproveTarget] = React.useState<PendingRequest | null>(null)
  const [overrideTargetFolder, setOverrideTargetFolder] = React.useState<string>('')
  const [rejectTarget, setRejectTarget] = React.useState<PendingRequest | null>(null)
  const [isSubmitting, setIsSubmitting] = React.useState<boolean>(false)
  const [isRefreshing, setIsRefreshing] = React.useState<boolean>(false)
  const [notification, setNotification] = React.useState<{ title: string; message: string; type: 'success' | 'error' } | null>(null)

  // Filter requests
  const filteredRequests = React.useMemo(() => {
    if (!searchQuery.trim()) return pendingRequests
    const q = searchQuery.toLowerCase()
    return pendingRequests.filter(
      (r) =>
        (r.studentName && r.studentName.toLowerCase().includes(q)) ||
        (r.lessonName && r.lessonName.toLowerCase().includes(q)) ||
        (r.originalFileName && r.originalFileName.toLowerCase().includes(q)) ||
        (r.requestedTargetFolderPath && r.requestedTargetFolderPath.toLowerCase().includes(q)) ||
        (r.note && r.note.toLowerCase().includes(q))
    )
  }, [pendingRequests, searchQuery])

  const handleRefresh = async () => {
    setIsRefreshing(true)
    await refreshRequests()
    setIsRefreshing(false)
  }

  const handleOpenApproveDialog = (req: PendingRequest) => {
    setApproveTarget(req)
    setOverrideTargetFolder(req.requestedTargetFolderPath || '')
  }

  const handleConfirmApprove = async () => {
    if (!approveTarget) return
    setIsSubmitting(true)
    try {
      await approveRequest(approveTarget.id, overrideTargetFolder.trim() || undefined)
      setApproveTarget(null)
      setNotification({
        title: 'שיעור אושר בהצלחה',
        message: `השיעור "${approveTarget.lessonName || approveTarget.originalFileName}" הועבר למאגר בנתיב: ${overrideTargetFolder || '(כללי)'}.`,
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה באישור שיעור',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsSubmitting(false)
    }
  }

  const handleConfirmReject = async () => {
    if (!rejectTarget) return
    setIsSubmitting(true)
    try {
      await rejectRequest(rejectTarget.id)
      setRejectTarget(null)
      setNotification({
        title: 'בקשה נדחתה',
        message: `בקשת השיעור "${rejectTarget.lessonName || rejectTarget.originalFileName}" נדחתה והוסרה מרשימת הממתינים.`,
        type: 'success',
      })
    } catch (e: any) {
      setNotification({
        title: 'שגיאה בדחיית שיעור',
        message: e.message || 'הפעולה נכשלה.',
        type: 'error',
      })
    } finally {
      setIsSubmitting(false)
    }
  }

  const formatDate = (iso: string) => {
    try {
      return new Date(iso).toLocaleDateString('he-IL', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
      })
    } catch {
      return iso
    }
  }

  return (
    <div className="space-y-4" dir="rtl">
      {/* Top Search & Filter Bar */}
      <div className="flex flex-col gap-3 rounded-xl border border-border bg-card p-4 shadow-sm sm:flex-row sm:items-center sm:justify-between">
        <div className="relative flex-1 max-w-md">
          <Search className="absolute right-3.5 top-1/2 h-4 w-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            value={searchQuery}
            onChange={(e) => setSearchQuery(e.target.value)}
            placeholder="חיפוש לפי שם תלמיד, שיעור, תיקייה או הערה..."
            className="h-10 pr-10 text-sm"
          />
        </div>

        <div className="flex items-center gap-2">
          <Badge variant="outline" className="h-8 gap-1.5 px-3 text-xs font-semibold">
            <span>סך בקשות:</span>
            <span className="font-bold text-foreground">{pendingRequests.length}</span>
          </Badge>

          <Button
            type="button"
            variant="ghost"
            size="icon"
            onClick={handleRefresh}
            disabled={isRefreshing}
            className="h-9 w-9 text-muted-foreground hover:text-foreground touch-manipulation"
            title="רענן רשימת בקשות"
          >
            <RefreshCw className={`h-4 w-4 ${isRefreshing ? 'animate-spin' : ''}`} />
          </Button>
        </div>
      </div>

      {/* Requests Table */}
      <Card>
        <CardContent className="p-0">
          {filteredRequests.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-16 text-center text-muted-foreground">
              <div className="mb-3 flex h-14 w-14 items-center justify-center rounded-full bg-secondary">
                <Inbox className="h-7 w-7 text-muted-foreground" />
              </div>
              <h3 className="text-lg font-bold text-foreground">
                {searchQuery ? 'לא נמצאו בקשות תואמות לחיפוש' : 'אין בקשות ממתינות לאישור'}
              </h3>
              <p className="mt-1 text-xs">
                {searchQuery
                  ? 'נסה לשנות את מילות החיפוש.'
                  : 'תלמידים המגישים שיעורים דרך מסך הקיוסק יופיעו כאן לבדיקה ואישור.'}
              </p>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead className="w-[180px] text-right">פעולות</TableHead>
                    <TableHead className="w-[140px] text-right">מועד הגשה</TableHead>
                    <TableHead className="w-[90px] text-right">נפח</TableHead>
                    <TableHead className="text-right">יעד מבוקש</TableHead>
                    <TableHead className="text-right">הערה</TableHead>
                    <TableHead className="text-right">שם התלמיד</TableHead>
                    <TableHead className="text-right">כותרת השיעור</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {filteredRequests.map((req) => {
                    const isPlayingThis = activeAudioRequest?.id === req.id
                    const mb = (req.fileSizeBytes / (1024 * 1024)).toFixed(1)
                    const lessonTitle = req.lessonName || req.originalFileName

                    return (
                      <TableRow
                        key={req.id}
                        className={`transition-colors ${
                          isPlayingThis ? 'bg-primary/5 border-r-4 border-r-primary' : ''
                        }`}
                      >
                        {/* Actions */}
                        <TableCell>
                          <div className="flex items-center gap-1.5">
                            {/* Play / Pause Toggle */}
                            <Button
                              type="button"
                              variant={isPlayingThis ? 'default' : 'outline'}
                              size="sm"
                              onClick={() => {
                                if (isPlayingThis) {
                                  closeAudio()
                                } else {
                                  playAudio(req)
                                }
                              }}
                              className={`h-8 gap-1 px-2.5 text-xs font-semibold touch-manipulation ${
                                isPlayingThis ? 'bg-primary text-primary-foreground' : ''
                              }`}
                              title={isPlayingThis ? 'עצור השמעה' : 'השמע שיעור'}
                            >
                              {isPlayingThis ? <Pause className="h-3.5 w-3.5" /> : <Play className="h-3.5 w-3.5" />}
                              <span>{isPlayingThis ? 'מנגן' : 'השמע'}</span>
                            </Button>

                            {/* Approve Button */}
                            <Button
                              type="button"
                              variant="default"
                              size="sm"
                              onClick={() => handleOpenApproveDialog(req)}
                              className="h-8 gap-1 bg-emerald-600 px-2.5 text-xs text-white hover:bg-emerald-700 touch-manipulation"
                              title="אישור שיעור והעברה למאגר"
                            >
                              <Check className="h-3.5 w-3.5" />
                              <span>אישור</span>
                            </Button>

                            {/* Reject Button */}
                            <Button
                              type="button"
                              variant="outline"
                              size="sm"
                              onClick={() => setRejectTarget(req)}
                              className="h-8 gap-1 border-destructive/30 px-2.5 text-xs text-destructive hover:bg-destructive/10 touch-manipulation"
                              title="דחיית בקשה"
                            >
                              <Ban className="h-3.5 w-3.5" />
                              <span>דחייה</span>
                            </Button>
                          </div>
                        </TableCell>

                        {/* Date */}
                        <TableCell className="font-mono text-xs text-muted-foreground whitespace-nowrap">
                          {formatDate(req.submittedAt)}
                        </TableCell>

                        {/* File Size */}
                        <TableCell className="font-mono text-xs text-muted-foreground">
                          {mb} מ&quot;ב
                        </TableCell>

                        {/* Target Folder */}
                        <TableCell className="text-muted-foreground">
                          <span className="truncate block max-w-[150px]" title={req.requestedTargetFolderPath || '(כללי)'}>
                            {req.requestedTargetFolderPath || '(כללי)'}
                          </span>
                        </TableCell>

                        {/* Note */}
                        <TableCell>
                          {req.note ? (
                            <button
                              type="button"
                              onClick={() => setSelectedNote(req)}
                              className="flex items-center gap-1.5 text-xs text-primary hover:underline"
                              title="לחץ לצפייה בהערה המלאה"
                            >
                              <FileText className="h-3.5 w-3.5 shrink-0" />
                              <span className="truncate max-w-[140px] block">{req.note}</span>
                            </button>
                          ) : (
                            <span className="text-muted-foreground text-xs opacity-50">—</span>
                          )}
                        </TableCell>

                        {/* Student Name */}
                        <TableCell className="font-semibold text-foreground whitespace-nowrap">
                          {req.studentName}
                        </TableCell>

                        {/* Lesson Title */}
                        <TableCell className="font-medium text-foreground">
                          <div className="flex items-center gap-1.5">
                            <Music className="h-4 w-4 shrink-0 text-muted-foreground" />
                            <span className="truncate max-w-[220px]" title={lessonTitle}>
                              {lessonTitle}
                            </span>
                          </div>
                        </TableCell>
                      </TableRow>
                    )
                  })}
                </TableBody>
              </Table>
            </div>
          )}
        </CardContent>
      </Card>

      {/* Note View Dialog */}
      <Dialog open={!!selectedNote} onOpenChange={(open) => !open && setSelectedNote(null)}>
        <DialogContent className="max-w-md text-right" dir="rtl">
          <DialogHeader>
            <DialogTitle className="text-lg font-bold text-foreground">
              הערת בקשה - {selectedNote?.lessonName || selectedNote?.originalFileName}
            </DialogTitle>
            <DialogDescription className="text-xs text-muted-foreground">
              מאת {selectedNote?.studentName} • הוגש ב-{selectedNote && formatDate(selectedNote.submittedAt)}
            </DialogDescription>
          </DialogHeader>

          <div className="my-4 rounded-lg border border-border bg-muted/40 p-4 text-sm text-foreground whitespace-pre-wrap leading-relaxed">
            {selectedNote?.note}
          </div>

          <DialogFooter>
            <Button type="button" variant="outline" onClick={() => setSelectedNote(null)}>
              סגור
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Smart Approve Dialog (with destination override) */}
      <Dialog open={!!approveTarget} onOpenChange={(open) => !open && setApproveTarget(null)}>
        <DialogContent className="max-w-md text-right" dir="rtl">
          <DialogHeader>
            <DialogTitle className="text-xl font-bold text-foreground">אישור בקשת שיעור</DialogTitle>
            <DialogDescription className="mt-1 text-sm text-muted-foreground">
              השיעור "{approveTarget?.lessonName || approveTarget?.originalFileName}" מאת{' '}
              <strong className="text-foreground">{approveTarget?.studentName}</strong> יאושר ויועבר למאגר השיעורים.
            </DialogDescription>
          </DialogHeader>

          <div className="my-4 space-y-2">
            <label className="text-xs font-semibold text-foreground">תיקיית יעד במאגר:</label>
            <Input
              value={overrideTargetFolder}
              onChange={(e) => setOverrideTargetFolder(e.target.value)}
              placeholder="נתיב תיקייה (למשל: עיון/בבא קמא)"
              className="h-10 text-sm"
              disabled={isSubmitting}
            />
            <p className="text-xs text-muted-foreground">
              באפשרותך להשאיר את הנתיב שביקש התלמיד או לשנותו לתיקייה אחרת במאגר.
            </p>
          </div>

          <DialogFooter className="flex flex-row items-center justify-end gap-3 sm:justify-end">
            <Button
              type="button"
              variant="outline"
              onClick={() => setApproveTarget(null)}
              disabled={isSubmitting}
              className="min-h-[44px] min-w-[90px] touch-manipulation"
            >
              ביטול
            </Button>
            <Button
              type="button"
              onClick={handleConfirmApprove}
              disabled={isSubmitting}
              className="min-h-[44px] min-w-[120px] bg-emerald-600 hover:bg-emerald-700 text-white touch-manipulation"
            >
              {isSubmitting ? 'מאשר ומעביר...' : 'אשר והעבר למאגר'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>

      {/* Confirm Reject Dialog */}
      <AdminConfirmDialog
        isOpen={!!rejectTarget}
        title="דחיית בקשת שיעור"
        description={`האם לדחות את בקשת השיעור "${rejectTarget?.lessonName || rejectTarget?.originalFileName}" מאת ${rejectTarget?.studentName}?\nהבקשה תימחק לצמיתות מרשימת הממתינים.`}
        confirmText="דחה בקשה"
        cancelText="ביטול"
        isDestructive={true}
        isLoading={isSubmitting}
        onConfirm={handleConfirmReject}
        onCancel={() => setRejectTarget(null)}
      />

      {/* General Notification Dialog */}
      {notification && (
        <AdminConfirmDialog
          isOpen={true}
          title={notification.title}
          description={notification.message}
          confirmText="הבנתי"
          cancelText=""
          onConfirm={() => setNotification(null)}
          onCancel={() => setNotification(null)}
        />
      )}
    </div>
  )
}
