import { useState } from 'react'
import {
  ScrollText,
  RefreshCw,
  Info,
  AlertTriangle,
  AlertCircle,
  Filter,
} from 'lucide-react'
import { Card, CardContent } from '@/components/ui/card'
import { Button } from '@/components/ui/button'
import { Badge } from '@/components/ui/badge'
import {
  Table,
  TableHeader,
  TableBody,
  TableRow,
  TableHead,
  TableCell,
} from '@/components/ui/table'
import { useAdminStore } from '@/admin/store/useAdminStore'
import type { LogCategory } from '@/bridge/bridgeTypes'

const CATEGORIES: Array<{ key: LogCategory | 'all'; label: string }> = [
  { key: 'all', label: 'הכל' },
  { key: 'Copy', label: 'העתקות' },
  { key: 'Request', label: 'בקשות שיעורים' },
  { key: 'Admin', label: 'פעולות מנהל' },
  { key: 'Security', label: 'אבטחה וסיסמאות' },
  { key: 'System', label: 'מערכת' },
]

export function LogsPane() {
  const { logs, logFilterCategory, refreshLogs } = useAdminStore()
  const [isRefreshing, setIsRefreshing] = useState<boolean>(false)

  const handleFilterChange = async (cat: LogCategory | 'all') => {
    setIsRefreshing(true)
    await refreshLogs(cat)
    setIsRefreshing(false)
  }

  const handleManualRefresh = async () => {
    setIsRefreshing(true)
    await refreshLogs()
    setIsRefreshing(false)
  }

  const formatDate = (iso: string) => {
    try {
      return new Date(iso).toLocaleString('he-IL', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit',
      })
    } catch {
      return iso
    }
  }

  const renderSeverityBadge = (severity: string | number) => {
    if (severity === 2 || severity === 'Error') {
      return (
        <Badge variant="destructive" className="gap-1 py-0.5 text-xs">
          <AlertCircle className="h-3 w-3" />
          <span>שגיאה</span>
        </Badge>
      )
    }
    if (severity === 1 || severity === 'Warning') {
      return (
        <Badge variant="outline" className="gap-1 border-amber-500/50 py-0.5 text-xs text-amber-600 dark:text-amber-400">
          <AlertTriangle className="h-3 w-3" />
          <span>אזהרה</span>
        </Badge>
      )
    }
    return (
      <Badge variant="secondary" className="gap-1 py-0.5 text-xs text-muted-foreground">
        <Info className="h-3 w-3" />
        <span>מידע</span>
      </Badge>
    )
  }

  const renderCategoryBadge = (cat: string) => {
    switch (cat) {
      case 'Copy':
        return <Badge variant="outline" className="border-blue-500/30 text-blue-600 dark:text-blue-400">העתקה</Badge>
      case 'Request':
        return <Badge variant="outline" className="border-amber-500/30 text-amber-600 dark:text-amber-400">בקשה</Badge>
      case 'Admin':
        return <Badge variant="outline" className="border-purple-500/30 text-purple-600 dark:text-purple-400">ניהול</Badge>
      case 'Security':
        return <Badge variant="outline" className="border-rose-500/30 text-rose-600 dark:text-rose-400">אבטחה</Badge>
      case 'System':
        return <Badge variant="outline" className="border-emerald-500/30 text-emerald-600 dark:text-emerald-400">מערכת</Badge>
      default:
        return <Badge variant="outline">{cat}</Badge>
    }
  }

  return (
    <div className="space-y-4" dir="rtl">
      {/* Top Filter and Actions Bar */}
      <div className="flex flex-col gap-3 rounded-xl border border-border bg-card p-4 shadow-sm sm:flex-row sm:items-center sm:justify-between">
        {/* Category Pills */}
        <div className="flex flex-wrap items-center gap-1.5">
          <span className="ml-2 text-xs font-semibold text-muted-foreground flex items-center gap-1">
            <Filter className="h-3.5 w-3.5" />
            <span>סינון:</span>
          </span>
          {CATEGORIES.map((cat) => {
            const isActive = logFilterCategory === cat.key
            return (
              <Button
                key={cat.key}
                type="button"
                variant={isActive ? 'default' : 'outline'}
                size="sm"
                onClick={() => handleFilterChange(cat.key)}
                className={`h-8 px-3 text-xs font-medium touch-manipulation ${
                  isActive ? 'bg-primary text-primary-foreground' : ''
                }`}
              >
                {cat.label}
              </Button>
            )
          })}
        </div>

        {/* Refresh and Count */}
        <div className="flex items-center gap-3">
          <Badge variant="outline" className="h-8 gap-1.5 px-3 text-xs font-mono">
            <span>רשומות:</span>
            <span className="font-bold text-foreground">{logs.length}</span>
          </Badge>
          <Button
            type="button"
            variant="ghost"
            size="icon"
            onClick={handleManualRefresh}
            disabled={isRefreshing}
            className="h-8 w-8 text-muted-foreground hover:text-foreground touch-manipulation"
            title="רענן יומן"
          >
            <RefreshCw className={`h-4 w-4 ${isRefreshing ? 'animate-spin' : ''}`} />
          </Button>
        </div>
      </div>

      {/* Logs Table */}
      <Card>
        <CardContent className="p-0">
          {logs.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-16 text-center text-muted-foreground">
              <div className="mb-3 flex h-14 w-14 items-center justify-center rounded-full bg-secondary">
                <ScrollText className="h-7 w-7 text-muted-foreground" />
              </div>
              <h3 className="text-lg font-bold text-foreground">אין רשומות ביומן המערכת</h3>
              <p className="mt-1 text-xs">
                פעולות העתקה, שינויי הגדרות ובקשות תלמידים יתועדו ויוצגו כאן.
              </p>
            </div>
          ) : (
            <div className="overflow-x-auto max-h-[600px] overflow-y-auto">
              <Table>
                <TableHeader className="sticky top-0 bg-card z-10 shadow-sm">
                  <TableRow>
                    <TableHead className="w-[180px] text-right">מועד וזמן</TableHead>
                    <TableHead className="w-[110px] text-right">קטגוריה</TableHead>
                    <TableHead className="w-[90px] text-right">חומרה</TableHead>
                    <TableHead className="w-[160px] text-right">פעולה</TableHead>
                    <TableHead className="text-right">תיאור ופרטים</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {(Array.isArray(logs) ? logs : []).map((log) => (
                    <TableRow key={log.id} className="hover:bg-muted/40 text-xs">
                      <TableCell className="font-mono text-muted-foreground whitespace-nowrap">
                        {formatDate(log.timestamp)}
                      </TableCell>
                      <TableCell>{renderCategoryBadge(log.category)}</TableCell>
                      <TableCell>{renderSeverityBadge(log.severity)}</TableCell>
                      <TableCell className="font-semibold text-foreground">{log.action}</TableCell>
                      <TableCell className="text-muted-foreground leading-relaxed">
                        {log.message}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
