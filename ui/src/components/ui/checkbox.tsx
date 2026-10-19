import * as React from 'react'
import { Check } from 'lucide-react'
import { cn } from '@/lib/utils'

export interface CheckboxProps
  extends Omit<React.InputHTMLAttributes<HTMLInputElement>, 'type'> {
  checked?: boolean
  onCheckedChange?: (checked: boolean) => void
}

export const Checkbox = React.forwardRef<HTMLInputElement, CheckboxProps>(
  ({ className, checked, onCheckedChange, onChange, disabled, ...props }, ref) => {
    return (
      <label
        onClick={(e) => e.stopPropagation()}
        className="relative inline-flex items-center justify-center p-2 cursor-pointer select-none -m-2"
      >
        <input
          type="checkbox"
          ref={ref}
          checked={checked}
          disabled={disabled}
          onChange={(e) => {
            onChange?.(e)
            onCheckedChange?.(e.target.checked)
          }}
          className="peer sr-only"
          {...props}
        />
        <span
          className={cn(
            'flex h-6 w-6 items-center justify-center rounded-lg border-2 border-border bg-card transition-all peer-focus-visible:ring-2 peer-focus-visible:ring-primary peer-disabled:cursor-not-allowed peer-disabled:opacity-50 peer-checked:bg-primary peer-checked:border-primary peer-checked:text-primary-foreground',
            className
          )}
        >
          {checked && <Check className="h-4 w-4 stroke-[3]" />}
        </span>
      </label>
    )
  }
)
Checkbox.displayName = 'Checkbox'
