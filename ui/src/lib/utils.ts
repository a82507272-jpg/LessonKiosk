import { clsx, type ClassValue } from 'clsx'
import { twMerge } from 'tailwind-merge'
import type { UsbDriveInfo } from '@/bridge/bridgeTypes'

export function cn(...inputs: ClassValue[]) {
  return twMerge(clsx(inputs))
}

export function localizeSizeUnits(text?: string): string {
  if (!text) return ''
  return text
    .replace(/\bTB\b/g, 'ט"ב')
    .replace(/\bGB\b/g, 'ג"ב')
    .replace(/\bMB\b/g, 'מ"ב')
    .replace(/\bKB\b/g, 'ק"ב')
    .replace(/\bB\b/g, 'ב׳')
}

export function formatHebrewSize(bytes?: number, gbDecimals = 2): string {
  if (!bytes || bytes <= 0) return '0 ק"ב'
  if (bytes < 1024 * 1024) {
    return `${Math.max(1, Math.round(bytes / 1024))} ק"ב`
  }
  const mb = bytes / (1024 * 1024)
  if (mb < 1000) {
    return `${mb.toFixed(1)} מ"ב`
  }
  const gb = mb / 1024
  return `${gb.toFixed(gbDecimals)} ג"ב`
}

export function formatDriveOptionLabel(d: UsbDriveInfo): string {
  const cleanLetter = (d.driveLetter || '').replace(/[\\/]+$/, '')
  let label = d.volumeLabel?.trim()
  if (!label && d.displayName) {
    const parts = d.displayName.split(' - ')
    label = parts[0]?.trim()
  }
  const name = label ? (label.includes(cleanLetter) ? label : `${label} (${cleanLetter})`) : `כונן (${cleanLetter})`
  return d.formattedTotalSize ? `${name} - ${localizeSizeUnits(d.formattedTotalSize)}` : name
}

