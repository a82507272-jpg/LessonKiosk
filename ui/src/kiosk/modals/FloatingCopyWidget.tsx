import * as React from 'react'
import type { CopyProgress } from '@/bridge/bridgeTypes'
import { Progress } from '@/components/ui/progress'
import { HardDriveDownload, Maximize2, UploadCloud } from 'lucide-react'
import { cn } from '@/lib/utils'

export interface FloatingCopyWidgetProps {
  progress: CopyProgress | null
  onRestore: () => void
  className?: string
}

export const FloatingCopyWidget: React.FC<FloatingCopyWidgetProps> = ({
  progress,
  onRestore,
  className,
}) => {
  const isUpload = progress?.copyMode === 'upload'
  const percent = Math.min(100, Math.max(0, progress?.percentOverall ?? 0))
  const roundedPct = Math.round(percent * 10) / 10
  const fileName = progress?.currentFileName || (isUpload ? 'מעלה שיעור...' : 'מעתיק...')
  const currentIdx = progress?.currentFileIndex ?? 0
  const totalFiles = progress?.totalFiles ?? 0

  return (
    <div
      role="button"
      tabIndex={0}
      onClick={onRestore}
      onKeyDown={(e) => e.key === 'Enter' && onRestore()}
      className={cn(
        'fixed bottom-14 left-6 z-[8000] w-80 bg-white/95 backdrop-blur-md border border-slate-300 shadow-xl rounded-2xl p-3.5 cursor-pointer hover:border-primary/50 transition-all select-none hover:shadow-2xl animate-in fade-in slide-in-from-bottom-4',
        className
      )}
    >
      <div className="flex items-center justify-between gap-2 mb-2">
        <div className="flex items-center gap-2">
          <div className="w-8 h-8 rounded-lg bg-blue-50 text-primary flex items-center justify-center">
            {isUpload ? (
              <UploadCloud className="w-4 h-4 animate-pulse" />
            ) : (
              <HardDriveDownload className="w-4 h-4 animate-pulse" />
            )}
          </div>
          <div>
            <p className="text-xs font-bold text-slate-800 leading-none">
              {isUpload ? 'מעלה ברקע' : 'מעתיק ברקע'}
            </p>
            <p className="text-[11px] text-slate-400 mt-0.5">
              {isUpload ? 'שיעור חדש' : totalFiles > 0 ? `${currentIdx} מתוך ${totalFiles}` : 'בתהליך'}
            </p>
          </div>
        </div>

        <div className="flex items-center gap-1 text-primary">
          <span className="text-xs font-bold">{roundedPct}%</span>
          <Maximize2 className="w-3.5 h-3.5 text-slate-400" />
        </div>
      </div>

      <Progress value={roundedPct} className="h-1.5 bg-slate-100 rounded-full mb-1.5" />

      <p className="text-[11px] text-slate-500 truncate dir-ltr text-right" title={fileName}>
        {fileName}
      </p>
    </div>
  )
}
