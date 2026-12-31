import * as React from 'react'
import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogFooter,
} from '@/components/ui/dialog'
import { Button } from '@/components/ui/button'
import { Progress } from '@/components/ui/progress'
import type { CopyProgress } from '@/bridge/bridgeTypes'
import { Minimize2, XCircle, HardDriveDownload, UploadCloud } from 'lucide-react'

export interface CopyProgressModalProps {
  open: boolean
  progress: CopyProgress | null
  onMinimize: () => void
  onCancel: () => void
}

function formatRemainingTime(seconds: number | null | undefined): string {
  if (seconds === null || seconds === undefined || isNaN(seconds) || seconds <= 0) {
    return ''
  }
  const secs = Math.round(seconds)
  if (secs < 60) {
    return `נותרו כ-${secs} שניות`
  }
  const mins = Math.floor(secs / 60)
  const remSecs = secs % 60
  if (mins < 60) {
    return remSecs > 0 ? `נותרו כ-${mins} דק' ו-${remSecs} שנ'` : `נותרו כ-${mins} דקות`
  }
  const hours = Math.floor(mins / 60)
  const remMins = mins % 60
  return remMins > 0 ? `נותרו כ-${hours} שע' ו-${remMins} דק'` : `נותרו כ-${hours} שעות`
}

export const CopyProgressModal: React.FC<CopyProgressModalProps> = ({
  open,
  progress,
  onMinimize,
  onCancel,
}) => {
  const isUpload = progress?.copyMode === 'upload'
  const percent = Math.min(100, Math.max(0, progress?.percentOverall ?? 0))
  const roundedPct = Math.round(percent * 10) / 10
  const fileName = progress?.currentFileName || (isUpload ? 'מעלה שיעור...' : 'מתחיל העתקה...')
  const currentIdx = progress?.currentFileIndex ?? 0
  const totalFiles = progress?.totalFiles ?? 0
  const bps = progress?.bytesPerSecond ?? 0
  const mbSpeed = (bps / (1024 * 1024)).toFixed(1)
  const timeRemaining = formatRemainingTime(progress?.estimatedSecondsRemaining)

  return (
    <Dialog open={open}>
      <DialogContent
        className="sm:max-w-md p-6 bg-white border border-slate-200 shadow-2xl rounded-2xl text-slate-900 select-none z-[10000]"
        onPointerDownOutside={(e) => e.preventDefault()}
      >
        <DialogHeader className="text-right">
          <DialogTitle className="flex items-center gap-2 text-xl font-bold text-slate-900">
            {isUpload ? (
              <UploadCloud className="w-6 h-6 text-primary animate-bounce" />
            ) : (
              <HardDriveDownload className="w-6 h-6 text-primary animate-bounce" />
            )}
            <span>{isUpload ? 'מעלה שיעור למערכת' : 'מעתיק שיעורים ל-USB'}</span>
          </DialogTitle>
        </DialogHeader>

        <div className="py-4 space-y-4 text-right">
          {/* Progress Bar & Percentage */}
          <div className="space-y-1.5">
            <div className="flex justify-between items-center text-sm font-semibold">
              <span className="text-primary font-bold text-lg">{roundedPct}%</span>
              <span className="text-slate-500">
                {isUpload ? (
                  progress?.currentFileTotalBytes && progress.currentFileTotalBytes > 0
                    ? `${((progress.currentFileBytesTransferred ?? 0) / (1024 * 1024)).toFixed(1)} מתוך ${(progress.currentFileTotalBytes / (1024 * 1024)).toFixed(1)} מ"ב`
                    : 'מעלה קובץ...'
                ) : totalFiles > 0 ? (
                  `${currentIdx} מתוך ${totalFiles} קבצים`
                ) : (
                  'מכין קבצים...'
                )}
              </span>
            </div>
            <Progress value={roundedPct} className="h-3 rounded-full bg-slate-100" />
          </div>

          {/* Current File */}
          <div className="bg-slate-50 p-3 rounded-xl border border-slate-100">
            <p className="text-xs text-slate-400 font-medium">קובץ נוכחי:</p>
            <p className="text-sm font-medium text-slate-800 truncate dir-ltr text-right" title={fileName}>
              {fileName}
            </p>
          </div>

          {/* Stats Bar */}
          <div className="flex items-center justify-between text-xs text-slate-500 pt-1">
            <span>מהירות: <strong className="text-slate-700">{mbSpeed} מ&quot;ב/שנ׳</strong></span>
            {timeRemaining && <span>{timeRemaining}</span>}
          </div>
        </div>

        <DialogFooter className="flex flex-row items-center justify-between gap-3 pt-2">
          <Button
            type="button"
            variant="outline"
            className="flex-1 min-h-[46px] border-slate-200 hover:bg-slate-100 text-slate-700 font-medium flex items-center justify-center gap-2"
            onClick={onMinimize}
          >
            <Minimize2 className="w-4 h-4" />
            <span>{isUpload ? 'מזער והמשך לעיין' : 'מזער והמשך בחירה'}</span>
          </Button>

          <Button
            type="button"
            variant="destructive"
            className="min-h-[46px] px-4 font-medium flex items-center justify-center gap-2"
            onClick={onCancel}
          >
            <XCircle className="w-4 h-4" />
            <span>ביטול</span>
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
