import * as React from 'react'
import { cn } from '@/lib/utils'

export interface ProgressProps extends React.HTMLAttributes<HTMLDivElement> {
  value?: number
  max?: number
  indicatorColor?: string
}

export function Progress({
  value = 0,
  max = 100,
  indicatorColor = 'bg-primary',
  className,
  ...props
}: ProgressProps) {
  const percentage = Math.min(100, Math.max(0, (value / max) * 100))

  return (
    <div
      className={cn(
        'relative h-3 w-full overflow-hidden rounded-full bg-secondary',
        className
      )}
      {...props}
    >
      <div
        className={cn('h-full w-full flex-1 transition-all duration-300 ease-in-out', indicatorColor)}
        style={{ transform: `translateX(${100 - percentage}%)` }}
      />
    </div>
  )
}
