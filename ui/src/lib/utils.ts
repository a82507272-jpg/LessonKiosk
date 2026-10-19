import { clsx, type ClassValue } from 'clsx'
import { twMerge } from 'tailwind-merge'
import type { UsbDriveInfo } from '@/bridge/bridgeTypes'

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs))
}

export function formatDriveOptionLabel(d: UsbDriveInfo): string {
  const cleanLetter = (d.driveLetter || '').replace(/[\\/]+$/, '')
  let label = d.volumeLabel?.trim()
  if (!label && d.displayName) {
    const parts = d.displayName.split(' - ')
    label = parts[0]?.trim()
  }
  const name = label ? (label.includes(cleanLetter) ? label : `${label} (${cleanLetter})`) : `כונן (${cleanLetter})`
  return d.formattedTotalSize ? `${name} - ${d.formattedTotalSize}` : name
}

