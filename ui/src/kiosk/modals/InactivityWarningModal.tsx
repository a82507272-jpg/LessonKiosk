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
import { Clock, Play } from 'lucide-react'

export interface InactivityWarningModalProps {
  open: boolean
  remainingSeconds: number
  onContinue: () => void
}

export const InactivityWarningModal: React.FC<InactivityWarningModalProps> = ({
  open,
  remainingSeconds,
  onContinue,
}) => {
  return (
    <Dialog open={open}>
      <DialogContent
        className="sm:max-w-md p-6 bg-white border border-amber-200 shadow-2xl rounded-2xl text-slate-900 select-none z-[10000] text-center"
        onPointerDownOutside={(e) => e.preventDefault()}
      >
        <DialogHeader className="flex flex-col items-center">
          <div className="w-16 h-16 rounded-2xl bg-amber-50 text-amber-600 flex items-center justify-center mb-2 shadow-inner">
            <Clock className="w-8 h-8 animate-spin" style={{ animationDuration: '6s' }} />
          </div>
          <DialogTitle className="text-xl font-bold text-slate-900">
            האם אתה עדיין כאן?
          </DialogTitle>
          <DialogDescription className="text-sm text-slate-500 mt-1">
            לא זוהתה פעילות במסך. כדי לשמור על פרטיותך, המערכת תתאפס בעוד:
          </DialogDescription>
        </DialogHeader>

        {/* Big countdown indicator */}
        <div className="py-6 flex flex-col items-center justify-center">
          <div className="w-24 h-24 rounded-full border-4 border-amber-400 bg-amber-50/50 flex flex-col items-center justify-center shadow-md animate-pulse">
            <span className="text-4xl font-extrabold text-amber-700 tracking-tight">
              {remainingSeconds}
            </span>
            <span className="text-xs font-semibold text-amber-600">שניות</span>
          </div>
        </div>

        <DialogFooter>
          <Button
            type="button"
            className="w-full min-h-[52px] text-base font-bold bg-primary hover:bg-primary/90 text-white shadow-md flex items-center justify-center gap-2 rounded-xl"
            onClick={onContinue}
            autoFocus
          >
            <Play className="w-5 h-5 fill-current" />
            <span>המשך בפעילות</span>
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
