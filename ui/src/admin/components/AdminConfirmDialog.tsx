import {
  Dialog,
  DialogContent,
  DialogHeader,
  DialogTitle,
  DialogDescription,
  DialogFooter,
} from '@/components/ui/dialog'
import { Button } from '@/components/ui/button'

export interface AdminConfirmDialogProps {
  isOpen: boolean
  title: string
  description?: string
  confirmText?: string
  cancelText?: string
  isDestructive?: boolean
  isLoading?: boolean
  onConfirm: () => void | Promise<void>
  onCancel: () => void
}

export function AdminConfirmDialog({
  isOpen,
  title,
  description,
  confirmText = 'אישור',
  cancelText = 'ביטול',
  isDestructive = false,
  isLoading = false,
  onConfirm,
  onCancel,
}: AdminConfirmDialogProps) {
  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onCancel()}>
      <DialogContent className="max-w-md text-right" dir="rtl">
        <DialogHeader>
          <DialogTitle className="text-xl font-bold text-foreground">{title}</DialogTitle>
          {description && (
            <DialogDescription className="mt-2 text-base leading-relaxed text-muted-foreground whitespace-pre-line">
              {description}
            </DialogDescription>
          )}
        </DialogHeader>

        <DialogFooter className="mt-6 flex flex-row items-center justify-end gap-3 sm:justify-end">
          {cancelText && (
            <Button
              type="button"
              variant="outline"
              onClick={onCancel}
              disabled={isLoading}
              className="min-h-[44px] min-w-[90px] touch-manipulation"
            >
              {cancelText}
            </Button>
          )}
          <Button
            type="button"
            variant={isDestructive ? 'destructive' : 'default'}
            onClick={onConfirm}
            disabled={isLoading}
            className="min-h-[44px] min-w-[100px] touch-manipulation"
          >
            {isLoading ? 'מבצע...' : confirmText}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  )
}
