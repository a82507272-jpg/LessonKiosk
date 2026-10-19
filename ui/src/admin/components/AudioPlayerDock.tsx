import * as React from 'react'
import {
  Play,
  Pause,
  RotateCcw,
  RotateCw,
  Volume2,
  VolumeX,
  X,
  Check,
  Ban,
  Activity,
} from 'lucide-react'
import { Button } from '@/components/ui/button'
import type { PendingRequest } from '@/bridge/bridgeTypes'

export interface AudioPlayerDockProps {
  request: PendingRequest | null
  onClose: () => void
  onApprove?: (req: PendingRequest) => void
  onReject?: (req: PendingRequest) => void
}

const PLAYBACK_SPEEDS = [1.0, 1.25, 1.5, 1.75, 2.0]

function formatSeconds(secs: number): string {
  if (isNaN(secs) || secs < 0) return '00:00'
  const total = Math.floor(secs)
  const s = total % 60
  const m = Math.floor((total / 60) % 60)
  const h = Math.floor(total / 3600)
  const pad = (n: number) => String(n).padStart(2, '0')
  if (h > 0) {
    return `${pad(h)}:${pad(m)}:${pad(s)}`
  }
  return `${pad(m)}:${pad(s)}`
}

export function AudioPlayerDock({
  request,
  onClose,
  onApprove,
  onReject,
}: AudioPlayerDockProps) {
  const audioRef = React.useRef<HTMLAudioElement | null>(null)
  const [isPlaying, setIsPlaying] = React.useState<boolean>(false)
  const [currentTime, setCurrentTime] = React.useState<number>(0)
  const [duration, setDuration] = React.useState<number>(0)
  const [speedIndex, setSpeedIndex] = React.useState<number>(0)
  const [volume, setVolume] = React.useState<number>(1)
  const [isMuted, setIsMuted] = React.useState<boolean>(false)
  const [isScrubbing, setIsScrubbing] = React.useState<boolean>(false)
  const [hasError, setHasError] = React.useState<boolean>(false)

  const audioUrl = React.useMemo(() => {
    if (!request) return ''
    if (request.audioUrl) return request.audioUrl
    if (request.pendingFilePath) {
      const fileName = request.pendingFilePath.split(/[\\/]/).pop() || ''
      return `https://media.kiosk/${encodeURIComponent(fileName)}`
    }
    return ''
  }, [request])

  // Play audio when url changes
  React.useEffect(() => {
    if (!audioRef.current || !audioUrl) return
    setHasError(false)
    setCurrentTime(0)
    audioRef.current.src = audioUrl
    audioRef.current.playbackRate = PLAYBACK_SPEEDS[speedIndex]
    audioRef.current.volume = isMuted ? 0 : volume
    audioRef.current.play().then(() => {
      setIsPlaying(true)
    }).catch((err) => {
      console.warn('Audio auto-play prevented or failed:', err)
      setIsPlaying(false)
    })
  }, [audioUrl])

  const togglePlay = () => {
    if (!audioRef.current || hasError) return
    if (isPlaying) {
      audioRef.current.pause()
      setIsPlaying(false)
    } else {
      audioRef.current.play().then(() => {
        setIsPlaying(true)
      }).catch((err) => {
        console.warn('Play error:', err)
      })
    }
  }

  const handleSkip = (seconds: number) => {
    if (!audioRef.current) return
    const newTime = Math.max(0, Math.min(duration || 0, audioRef.current.currentTime + seconds))
    audioRef.current.currentTime = newTime
    setCurrentTime(newTime)
  }

  const handleCycleSpeed = () => {
    const nextIdx = (speedIndex + 1) % PLAYBACK_SPEEDS.length
    setSpeedIndex(nextIdx)
    if (audioRef.current) {
      audioRef.current.playbackRate = PLAYBACK_SPEEDS[nextIdx]
    }
  }

  const handleToggleMute = () => {
    if (!audioRef.current) return
    const next = !isMuted
    setIsMuted(next)
    audioRef.current.muted = next
  }

  const handleVolumeChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const val = parseFloat(e.target.value)
    setVolume(val)
    setIsMuted(val === 0)
    if (audioRef.current) {
      audioRef.current.volume = val
      audioRef.current.muted = (val === 0)
    }
  }

  const handleScrubberChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const val = parseFloat(e.target.value)
    setCurrentTime(val)
    if (audioRef.current) {
      audioRef.current.currentTime = val
    }
    setIsScrubbing(false)
  }

  if (!request) return null

  const lessonTitle = request.lessonName || request.originalFileName || 'שיעור'

  return (
    <div
      role="region"
      aria-label="נגן שמע מעוגן"
      className="fixed bottom-12 left-0 right-0 z-40 border-t border-border bg-card/95 px-6 py-3.5 shadow-2xl backdrop-blur-md"
      dir="rtl"
    >
      <audio
        ref={audioRef}
        onTimeUpdate={() => {
          if (!isScrubbing && audioRef.current) {
            setCurrentTime(audioRef.current.currentTime)
          }
        }}
        onLoadedMetadata={() => {
          if (audioRef.current) {
            setDuration(audioRef.current.duration || 0)
          }
        }}
        onEnded={() => setIsPlaying(false)}
        onError={() => {
          setHasError(true)
          setIsPlaying(false)
        }}
      />

      <div className="mx-auto flex max-w-7xl items-center justify-between gap-4">
        {/* Info Column */}
        <div className="flex min-w-[200px] max-w-xs items-center gap-3">
          <div className="flex h-10 w-10 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary">
            <Activity className={`h-5 w-5 ${isPlaying ? 'animate-pulse text-primary' : 'text-muted-foreground'}`} />
          </div>
          <div className="min-w-0">
            <h4 className="truncate text-sm font-semibold text-foreground" title={lessonTitle}>
              {lessonTitle}
            </h4>
            <p className="truncate text-xs text-muted-foreground">
              מאת: {request.studentName}
            </p>
          </div>
        </div>

        {/* Center Controls & Scrubber */}
        <div className="flex flex-1 flex-col items-center gap-1 px-4">
          <div className="flex items-center gap-3">
            <Button
              type="button"
              variant="ghost"
              size="icon"
              onClick={() => handleSkip(-15)}
              className="h-9 w-9 text-muted-foreground hover:text-foreground"
              title="15 שניות אחורה"
            >
              <RotateCcw className="h-4 w-4" />
            </Button>

            <Button
              type="button"
              variant="default"
              size="icon"
              onClick={togglePlay}
              className="h-10 w-10 rounded-full bg-primary text-primary-foreground shadow-md hover:bg-primary/90"
              title={isPlaying ? 'השהה' : 'המשך השמעה'}
            >
              {isPlaying ? <Pause className="h-5 w-5" /> : <Play className="h-5 w-5 translate-x-[-1px]" />}
            </Button>

            <Button
              type="button"
              variant="ghost"
              size="icon"
              onClick={() => handleSkip(15)}
              className="h-9 w-9 text-muted-foreground hover:text-foreground"
              title="15 שניות קדימה"
            >
              <RotateCw className="h-4 w-4" />
            </Button>

            {/* Speed Multiplier Button */}
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={handleCycleSpeed}
              className="h-8 px-2 text-xs font-semibold"
              title="שינוי מהירות השמעה"
            >
              {PLAYBACK_SPEEDS[speedIndex]}x
            </Button>
          </div>

          {/* Scrubber Range Bar */}
          <div className="flex w-full max-w-xl items-center gap-3 text-xs text-muted-foreground">
            <span className="w-12 text-left font-mono">{formatSeconds(currentTime)}</span>
            <input
              type="range"
              min={0}
              max={duration || 100}
              step={0.5}
              value={currentTime}
              onMouseDown={() => setIsScrubbing(true)}
              onTouchStart={() => setIsScrubbing(true)}
              onChange={handleScrubberChange}
              className="h-1.5 flex-1 cursor-pointer appearance-none rounded-lg bg-secondary accent-primary"
            />
            <span className="w-12 text-right font-mono">{formatSeconds(duration)}</span>
          </div>

          {hasError && (
            <p className="text-xs text-destructive">
              שגיאה: לא ניתן לנגן קובץ זה (ייתכן שאינו בפורמט נתמך כגון MP3/WAV).
            </p>
          )}
        </div>

        {/* Volume & Actions */}
        <div className="flex items-center gap-4">
          {/* Volume Control */}
          <div className="hidden items-center gap-2 md:flex">
            <Button
              type="button"
              variant="ghost"
              size="icon"
              onClick={handleToggleMute}
              className="h-8 w-8 text-muted-foreground hover:text-foreground"
            >
              {isMuted || volume === 0 ? <VolumeX className="h-4 w-4" /> : <Volume2 className="h-4 w-4" />}
            </Button>
            <input
              type="range"
              min={0}
              max={1}
              step={0.05}
              value={isMuted ? 0 : volume}
              onChange={handleVolumeChange}
              className="h-1.5 w-16 cursor-pointer appearance-none rounded-lg bg-secondary accent-primary"
            />
          </div>

          {/* Quick Approve / Reject in Player */}
          {onApprove && (
            <Button
              type="button"
              variant="default"
              size="sm"
              onClick={() => onApprove(request)}
              className="h-9 gap-1.5 bg-emerald-600 px-3 text-white hover:bg-emerald-700"
            >
              <Check className="h-4 w-4" />
              <span>אישור</span>
            </Button>
          )}

          {onReject && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => onReject(request)}
              className="h-9 gap-1.5 border-destructive/30 text-destructive hover:bg-destructive/10"
            >
              <Ban className="h-4 w-4" />
              <span>דחייה</span>
            </Button>
          )}

          {/* Close Player */}
          <Button
            type="button"
            variant="ghost"
            size="icon"
            onClick={onClose}
            className="h-8 w-8 text-muted-foreground hover:text-foreground"
            title="סגירת נגן"
          >
            <X className="h-4 w-4" />
          </Button>
        </div>
      </div>
    </div>
  )
}
