import * as React from 'react'
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog'
import { Button } from '@/components/ui/button'
import type { CompletedJobSummary } from '@/kiosk/store/useKioskStore'
import { CheckCircle2, AlertTriangle, XCircle } from 'lucide-react'

export interface CopyCompletionModalProps {
  summary: CompletedJobSummary | null
  onClose: () => void
}

export const CopyCompletionModal: React.FC<CopyCompletionModalProps> = ({
  summary,
  onClose,
}) => {
  if (!summary) return null

  const isUpload = summary.copyMode === 'upload'
  const statusLower = (summary.status || '').toLowerCase()
  const isSuccess = statusLower === 'completed' && summary.filesFailed === 0
  const isPartial = statusLower === 'completedwitherrors' || (summary.filesFailed > 0 && summary.filesCompleted > 0)
  const isCancelled = statusLower === 'cancelled'
  const isFaulted = statusLower === 'faulted' || (!isSuccess && !isPartial && !isCancelled)

  let title = isUpload ? 'העלאת השיעור הושלמה בהצלחה!' : 'ההעתקה הושלמה בהצלחה!'
  let icon = <CheckCircle2 className="w-12 h-12 text-emerald-500" />
  let message = isUpload
    ? 'השיעור הועלה בהצלחה למערכת וממתין לאישור האחראי.'
    : `${summary.filesCompleted} קבצים הועתקו בהצלחה לתיקיית '${summary.destLabel || 'שיעורים שהועתקו'}' בכונן ה-USB.`

  if (isPartial) {
    title = isUpload ? 'העלאת השיעור נכשלה בחלקה' : 'ההעתקה הושלמה עם שגיאות'
    icon = <AlertTriangle className="w-12 h-12 text-amber-500" />
    message = `${summary.filesCompleted} קבצים הועתקו בהצלחה, אך ${summary.filesFailed} קבצים נכשלו.`
  } else if (isCancelled) {
    title = isUpload ? 'העלאת השיעור בוטלה' : 'ההעתקה בוטלה'
    icon = <XCircle className="w-12 h-12 text-slate-400" />
    message = isUpload ? 'העלאת השיעור בוטלה לבקשתך.' : 'העתקת הקבצים בוטלה לפי בקשתך.'
  } else if (isFaulted) {
    title = isUpload ? 'שגיאה בהעלאת השיעור' : 'שגיאה בהעתקת קבצים'
    icon = <XCircle className="w-12 h-12 text-rose-500" />
    message = summary.errorMessage || (isUpload ? 'אירעה שגיאה במהלך העלאת השיעור.' : 'אירעה שגיאה בלתי צפויה במהלך העתקת הקבצים.')
  }

  return (
    <Dialog open={true}>
      <DialogContent
        className="sm:max-w-md p-6 bg-white border border-slate-200 shadow-2xl rounded-2xl text-slate-900 select-none z-[10000] text-center"
        onPointerDownOutside={(e) => e.preventDefault()}
      >
        <DialogHeader className="flex flex-col items-center">
          <div className="mb-2">{icon}</div>
          <DialogTitle className="text-xl font-bold text-slate-900">
            {title}
          </DialogTitle>
          <DialogDescription className="text-sm text-slate-600 mt-2">
            {message}
          </DialogDescription>
        </DialogHeader>

        <DialogFooter className="pt-4">
          <Button
            type="button"
            className="w-full min-h-[48px] text-base font-semibold bg-primary hover:bg-primary/90 text-white rounded-xl"
            onClick={onClose}
            autoFocus
          >
            אישור
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
