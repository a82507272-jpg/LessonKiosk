import {
  HardDrive,
  Music,
  Inbox,
  FolderTree,
  Settings,
  ScrollText,
  ArrowLeft,
  Sparkles,
} from 'lucide-react'
import { Card, CardHeader, CardTitle, CardContent } from '@/components/ui/card'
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
import { localizeSizeUnits } from '@/lib/utils'

export function DashboardPane() {
  const {
    drives,
    pendingRequests,
    totalLessonsCount,
    appConfig,
    systemInfo,
    setActivePane,
  } = useAdminStore()

  // Format USB Drive info
  const firstDrive = drives[0]
  const usbText = firstDrive
    ? `${localizeSizeUnits(firstDrive.formattedAvailableSpace)} פנוי (${firstDrive.driveLetter})`
    : 'אין כונן מחובר'

  // Format dates
  const formatDate = (iso: string) => {
    try {
      return new Date(iso).toLocaleDateString('he-IL', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
      })
    } catch {
      return iso
    }
  }

  const recentRequests = Array.isArray(pendingRequests) ? pendingRequests.slice(0, 5) : []

  return (
    <div className="space-y-6" dir="rtl">
      {/* Welcome Banner */}
      <div className="flex flex-col justify-between gap-4 rounded-xl border border-border bg-card p-6 shadow-sm md:flex-row md:items-center">
        <div>
          <h2 className="text-2xl font-bold tracking-tight text-foreground">
            שלום למנהל המערכת 👋
          </h2>
          <p className="mt-1 text-sm text-muted-foreground">
            {appConfig?.studioName ? `עמדת ${appConfig.studioName}` : 'עמדת שמעתא'} — לוח בקרה מרכזי וסטטוס פעילות העמדה
          </p>
        </div>
        <div className="flex items-center gap-2">
          <Badge variant="outline" className="gap-1.5 py-1 text-xs font-mono">
            <span className="h-2 w-2 rounded-full bg-emerald-500 animate-pulse" />
            מערכת פעילה ({systemInfo?.appVersion || '1.2.0'})
          </Badge>
          {systemInfo?.machineName && (
            <Badge variant="secondary" className="py-1 text-xs font-mono">
              מחשב: {systemInfo.machineName}
            </Badge>
          )}
        </div>
      </div>

      {/* 4 KPI Cards */}
      <div className="grid grid-cols-1 gap-5 sm:grid-cols-2 lg:grid-cols-4">
        {/* KPI 1: USB */}
        <Card className="hover:border-primary/40 transition-colors">
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">
              כונני USB מחוברים
            </CardTitle>
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-blue-500/10 text-blue-600 dark:text-blue-400">
              <HardDrive className="h-4 w-4" />
            </div>
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-foreground">{drives.length}</div>
            <p className="mt-1 truncate text-xs text-muted-foreground" title={usbText}>
              {usbText}
            </p>
          </CardContent>
        </Card>

        {/* KPI 2: Total Lessons */}
        <Card className="hover:border-primary/40 transition-colors">
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">
              שיעורים במאגר
            </CardTitle>
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-indigo-500/10 text-indigo-600 dark:text-indigo-400">
              <Music className="h-4 w-4" />
            </div>
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-foreground">{totalLessonsCount}</div>
            <p className="mt-1 truncate text-xs text-muted-foreground" title={appConfig?.lessonsRootPath}>
              שורש: {appConfig?.lessonsRootPath || 'C:\\Lessons'}
            </p>
          </CardContent>
        </Card>

        {/* KPI 3: Pending Requests */}
        <Card
          className={`cursor-pointer transition-colors ${
            pendingRequests.length > 0 ? 'border-amber-500/40 bg-amber-500/5 hover:border-amber-500' : 'hover:border-primary/40'
          }`}
          onClick={() => setActivePane('requests')}
        >
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">
              בקשות ממתינות
            </CardTitle>
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-amber-500/10 text-amber-600 dark:text-amber-400">
              <Inbox className="h-4 w-4" />
            </div>
          </CardHeader>
          <CardContent>
            <div className="flex items-center gap-2">
              <span className="text-2xl font-bold text-foreground">{pendingRequests.length}</span>
              {pendingRequests.length > 0 && (
                <Badge variant="destructive" className="animate-pulse text-xs">
                  ממתין לאישור
                </Badge>
              )}
            </div>
            <p className="mt-1 text-xs text-muted-foreground">
              לחץ לצפייה והשמעה
            </p>
          </CardContent>
        </Card>

        {/* KPI 4: Announcements & Status */}
        <Card className="hover:border-primary/40 transition-colors">
          <CardHeader className="flex flex-row items-center justify-between pb-2">
            <CardTitle className="text-sm font-medium text-muted-foreground">
              הודעות ומיתוג
            </CardTitle>
            <div className="flex h-8 w-8 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 dark:text-emerald-400">
              <Sparkles className="h-4 w-4" />
            </div>
          </CardHeader>
          <CardContent>
            <div className="text-2xl font-bold text-foreground">
              {appConfig?.idleAnnouncementEnabled ? 'פעילה' : 'כבויה'}
            </div>
            <p className="mt-1 truncate text-xs text-muted-foreground">
              {appConfig?.idleAnnouncementTitle || 'הודעת מערכת'}
            </p>
          </CardContent>
        </Card>
      </div>

      {/* Recent Requests Table Section */}
      <Card>
        <CardHeader className="flex flex-row items-center justify-between pb-3">
          <div>
            <CardTitle className="text-lg font-bold text-foreground">
              בקשות אחרונות שהוגשו מעמדת הקיוסק
            </CardTitle>
            <p className="text-xs text-muted-foreground">
              5 הבקשות האחרונות שהגישו תלמידים לאישור והעברה למאגר
            </p>
          </div>
          {pendingRequests.length > 0 && (
            <Button
              variant="outline"
              size="sm"
              onClick={() => setActivePane('requests')}
              className="gap-1.5 text-xs font-semibold"
            >
              <span>לכל הבקשות ({pendingRequests.length})</span>
              <ArrowLeft className="h-3.5 w-3.5" />
            </Button>
          )}
        </CardHeader>
        <CardContent>
          {recentRequests.length === 0 ? (
            <div className="flex flex-col items-center justify-center py-12 text-center text-muted-foreground">
              <div className="mb-3 flex h-12 w-12 items-center justify-center rounded-full bg-secondary">
                <Inbox className="h-6 w-6 text-muted-foreground" />
              </div>
              <p className="text-base font-medium">אין בקשות ממתינות לאישור כרגע</p>
              <p className="mt-1 text-xs">כאשר תלמיד יגיש שיעור חדש, הוא יופיע כאן מיידית.</p>
            </div>
          ) : (
            <div className="overflow-x-auto">
              <Table>
                <TableHeader>
                  <TableRow>
                    <TableHead className="w-[170px] text-right">מועד הגשה</TableHead>
                    <TableHead className="text-right">שם המגיש</TableHead>
                    <TableHead className="text-right">כותרת השיעור</TableHead>
                    <TableHead className="text-right">תיקיית יעד מבוקשת</TableHead>
                    <TableHead className="text-right">הערה</TableHead>
                  </TableRow>
                </TableHeader>
                <TableBody>
                  {recentRequests.map((req) => (
                    <TableRow key={req.id} className="cursor-pointer hover:bg-muted/50" onClick={() => setActivePane('requests')}>
                      <TableCell className="font-mono text-xs text-muted-foreground">
                        {formatDate(req.submittedAt)}
                      </TableCell>
                      <TableCell className="font-semibold text-foreground">
                        {req.studentName}
                      </TableCell>
                      <TableCell className="text-foreground">
                        {req.lessonName || req.originalFileName}
                      </TableCell>
                      <TableCell className="text-muted-foreground">
                        {req.requestedTargetFolderPath || '(כללי)'}
                      </TableCell>
                      <TableCell className="max-w-[200px] truncate text-xs text-muted-foreground" title={req.note || ''}>
                        {req.note || '—'}
                      </TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            </div>
          )}
        </CardContent>
      </Card>

      {/* Quick Navigation Cards */}
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <Button
          type="button"
          variant="outline"
          onClick={() => setActivePane('folders')}
          className="flex h-20 items-center justify-start gap-4 p-4 text-right hover:border-primary/50"
        >
          <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-lg bg-blue-500/10 text-primary">
            <FolderTree className="h-6 w-6" />
          </div>
          <div>
            <div className="font-bold text-foreground">סייר ניהול תיקיות</div>
            <div className="text-xs text-muted-foreground">הגנת סיסמה, מחיקה ושינוי שם</div>
          </div>
        </Button>

        <Button
          type="button"
          variant="outline"
          onClick={() => setActivePane('settings')}
          className="flex h-20 items-center justify-start gap-4 p-4 text-right hover:border-primary/50"
        >
          <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-lg bg-emerald-500/10 text-emerald-600 dark:text-emerald-400">
            <Settings className="h-6 w-6" />
          </div>
          <div>
            <div className="font-bold text-foreground">הגדרות מערכת</div>
            <div className="text-xs text-muted-foreground">ספריית שורש, סיסמאות ומודעות</div>
          </div>
        </Button>

        <Button
          type="button"
          variant="outline"
          onClick={() => setActivePane('logs')}
          className="flex h-20 items-center justify-start gap-4 p-4 text-right hover:border-primary/50"
        >
          <div className="flex h-12 w-12 shrink-0 items-center justify-center rounded-lg bg-purple-500/10 text-purple-600 dark:text-purple-400">
            <ScrollText className="h-6 w-6" />
          </div>
          <div>
            <div className="font-bold text-foreground">יומן פעילות</div>
            <div className="text-xs text-muted-foreground">צפייה ברישומי העתקות ובקשות</div>
          </div>
        </Button>
      </div>
    </div>
  )
}
