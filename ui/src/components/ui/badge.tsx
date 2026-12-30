import * as React from 'react'
import { cn } from '@/lib/utils'

export type BadgeVariant = 'default' | 'secondary' | 'destructive' | 'outline' | 'success' | 'warning'

const variantClasses: Record<BadgeVariant, string> = {
  default: 'border-transparent bg-primary/20 text-primary border-primary/30',
  secondary: 'border-transparent bg-secondary text-secondary-foreground',
  destructive: 'border-transparent bg-destructive/20 text-destructive border-destructive/30',
  outline: 'text-foreground border-border',
  success: 'border-transparent bg-emerald-500/20 text-emerald-400 border-emerald-500/30',
  warning: 'border-transparent bg-amber-500/20 text-amber-400 border-amber-500/30',
}

export function badgeVariants({
  variant = 'default',
  className,
}: {
  variant?: BadgeVariant
  className?: string
} = {}) {
  return cn(
    'inline-flex items-center rounded-lg border px-2.5 py-1 text-xs font-semibold transition-colors focus:outline-none focus:ring-2 focus:ring-ring focus:ring-offset-2 select-none',
    variantClasses[variant],
    className
  )
}

export interface BadgeProps extends React.HTMLAttributes<HTMLDivElement> {
  variant?: BadgeVariant
}

export function Badge({ className, variant = 'default', ...props }: BadgeProps) {
  return <div className={badgeVariants({ variant, className })} {...props} />
}

