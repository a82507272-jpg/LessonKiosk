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
import { Input } from '@/components/ui/input'

export interface AdminPromptDialogProps {
  isOpen: boolean
  title: string
  description?: string
  placeholder?: string
  initialValue?: string
  confirmText?: string
  cancelText?: string
  isLoading?: boolean
  onConfirm: (value: string) => void | Promise<void>
  onCancel: () => void
}

export function AdminPromptDialog({
  isOpen,
  title,
  description,
  placeholder = '',
  initialValue = '',
  confirmText = 'אישור',
  cancelText = 'ביטול',
  isLoading = false,
  onConfirm,
  onCancel,
}: AdminPromptDialogProps) {
  const [value, setValue] = React.useState<string>(initialValue)

  React.useEffect(() => {
    setValue(initialValue)
  }, [initialValue, isOpen])

  const handleSubmit = (e?: React.FormEvent) => {
    e?.preventDefault()
    if (!value.trim() || isLoading) return
    onConfirm(value.trim())
  }

  return (
    <Dialog open={isOpen} onOpenChange={(open) => !open && onCancel()}>
      <DialogContent className="max-w-md text-right" dir="rtl">
        <form onSubmit={handleSubmit}>
          <DialogHeader>
            <DialogTitle className="text-xl font-bold text-foreground">{title}</DialogTitle>
            {description && (
              <DialogDescription className="mt-2 text-sm text-muted-foreground whitespace-pre-line">
                {description}
              </DialogDescription>
            )}
          </DialogHeader>

          <div className="my-6">
            <Input
              value={value}
              onChange={(e) => setValue(e.target.value)}
              placeholder={placeholder}
              className="h-12 text-base"
              autoFocus
              disabled={isLoading}
            />
          </div>

          <DialogFooter className="flex flex-row items-center justify-end gap-3 sm:justify-end">
            <Button
              type="button"
              variant="outline"
              onClick={onCancel}
              disabled={isLoading}
              className="min-h-[44px] min-w-[90px] touch-manipulation"
            >
              {cancelText}
            </Button>
            <Button
              type="submit"
              disabled={!value.trim() || isLoading}
              className="min-h-[44px] min-w-[100px] touch-manipulation"
            >
              {isLoading ? 'מבצע...' : confirmText}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
