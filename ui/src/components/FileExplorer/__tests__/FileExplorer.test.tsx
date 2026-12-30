import { render, screen, fireEvent } from '@testing-library/react'
import { describe, it, expect, vi } from 'vitest'
import { FileExplorer } from '../FileExplorer'
import { sortFiles } from '../hebrewSort'
import type { FolderNode, LessonFile } from '@/bridge/bridgeTypes'

const mockFolders: FolderNode[] = [
  {
    name: 'בבא בתרא',
    relativePath: 'גמרא/בבא בתרא',
    fullPath: 'C:\\Lessons\\גמרא\\בבא בתרא',
    isPasswordProtected: false,
    subFolders: [],
    files: [],
    fileCount: 5,
  },
  {
    name: 'אורחות חיים',
    relativePath: 'מוסר/אורחות חיים',
    fullPath: 'C:\\Lessons\\מוסר\\אורחות חיים',
    isPasswordProtected: true,
    subFolders: [],
    files: [],
    fileCount: 2,
  },
]

const mockFiles: LessonFile[] = [
  {
    fileName: 'שיעור א - הקדמה.mp3',
    relativePath: 'שיעור א - הקדמה.mp3',
    fullPath: 'C:\\Lessons\\שיעור א - הקדמה.mp3',
    sizeBytes: 15 * 1024 * 1024,
    fileExtension: '.mp3',
    lastModified: '2026-10-15T10:00:00Z',
    formattedDuration: '45:12',
    formattedSize: '15.0 MB',
  },
  {
    fileName: 'שיעור ב - פרק ראשון.mp3',
    relativePath: 'שיעור ב - פרק ראשון.mp3',
    fullPath: 'C:\\Lessons\\שיעור ב - פרק ראשון.mp3',
    sizeBytes: 25 * 1024 * 1024,
    fileExtension: '.mp3',
    lastModified: '2026-10-16T10:00:00Z',
    formattedDuration: '58:40',
    formattedSize: '25.0 MB',
  },
]

describe('FileExplorer Component', () => {
  it('renders folders and files with proper icons and names', () => {
    render(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={vi.fn()}
        onSelectionChange={vi.fn()}
      />
    )

    expect(screen.getByText('בבא בתרא')).toBeInTheDocument()
    expect(screen.getByText('אורחות חיים')).toBeInTheDocument()
    expect(screen.getByText('שיעור א - הקדמה.mp3')).toBeInTheDocument()
    expect(screen.getByText('שיעור ב - פרק ראשון.mp3')).toBeInTheDocument()
    expect(screen.getByText('מוגן')).toBeInTheDocument() // password protected badge
  })

  it('clicking a folder row navigates into that folder', () => {
    const handleNavigate = vi.fn()
    render(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={handleNavigate}
        onSelectionChange={vi.fn()}
      />
    )

    const folderRow = screen.getByTestId('folder-row-בבא בתרא')
    fireEvent.click(folderRow)

    expect(handleNavigate).toHaveBeenCalledWith('גמרא/בבא בתרא')
  })

  it('clicking folder checkbox selects it without navigating', () => {
    const handleNavigate = vi.fn()
    const handleSelectionChange = vi.fn()

    render(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={handleNavigate}
        onSelectionChange={handleSelectionChange}
      />
    )

    const checkbox = screen.getByLabelText('בחר תיקייה בבא בתרא')
    fireEvent.click(checkbox)

    expect(handleNavigate).not.toHaveBeenCalled()
    expect(handleSelectionChange).toHaveBeenCalled()
    const updatedSet = handleSelectionChange.mock.calls[0][0] as Set<string>
    expect(updatedSet.has('גמרא/בבא בתרא')).toBe(true)
  })

  it('clicking file checkbox or row selects the file', () => {
    const handleSelectionChange = vi.fn()

    render(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={vi.fn()}
        onSelectionChange={handleSelectionChange}
      />
    )

    const fileRow = screen.getByTestId('file-row-שיעור א - הקדמה.mp3')
    fireEvent.click(fileRow)

    expect(handleSelectionChange).toHaveBeenCalled()
    const updatedSet = handleSelectionChange.mock.calls[0][0] as Set<string>
    expect(updatedSet.has('שיעור א - הקדמה.mp3')).toBe(true)
  })

  it('toggles select all and deselect all via header button', () => {
    const handleSelectionChange = vi.fn()

    // 1. Initially nothing selected -> button displays 'בחר הכל'
    const { rerender } = render(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={vi.fn()}
        onSelectionChange={handleSelectionChange}
      />
    )

    const selectAllBtn = screen.getByTestId('select-all-checkbox')
    expect(selectAllBtn).toHaveTextContent('בחר הכל')
    fireEvent.click(selectAllBtn)

    expect(handleSelectionChange).toHaveBeenCalledTimes(1)
    const allSet = handleSelectionChange.mock.calls[0][0] as Set<string>
    expect(allSet.size).toBe(4) // 2 folders + 2 files

    // 2. Partial selection (1 item) -> button still displays 'בחר הכל'
    rerender(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set(['שיעור א - הקדמה.mp3'])}
        onNavigate={vi.fn()}
        onSelectionChange={handleSelectionChange}
      />
    )
    expect(screen.getByTestId('select-all-checkbox')).toHaveTextContent('בחר הכל')

    // 3. All items selected -> button displays 'בטל בחירה'
    const fullSet = new Set([
      'גמרא/בבא בתרא',
      'מוסר/אורחות חיים',
      'שיעור א - הקדמה.mp3',
      'שיעור ב - פרק ראשון.mp3',
    ])
    rerender(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={fullSet}
        onNavigate={vi.fn()}
        onSelectionChange={handleSelectionChange}
      />
    )

    const deselectBtn = screen.getByTestId('select-all-checkbox')
    expect(deselectBtn).toHaveTextContent('בטל בחירה')
    fireEvent.click(deselectBtn)

    expect(handleSelectionChange).toHaveBeenCalledTimes(2)
    const clearedSet = handleSelectionChange.mock.calls[1][0] as Set<string>
    expect(clearedSet.size).toBe(0)
  })

  it('filters items by search input', () => {
    render(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={vi.fn()}
        onSelectionChange={vi.fn()}
      />
    )

    const searchInput = screen.getByPlaceholderText('סינון בתיקייה זו...')
    fireEvent.change(searchInput, { target: { value: 'בבא' } })

    expect(screen.getByText('בבא בתרא')).toBeInTheDocument()
    expect(screen.queryByText('אורחות חיים')).not.toBeInTheDocument()
    expect(screen.queryByText('שיעור א - הקדמה.mp3')).not.toBeInTheDocument()
  })

  it('calls onFolderPasswordRequired when clicking a locked folder', async () => {
    const handleNavigate = vi.fn()
    const handlePasswordPrompt = vi.fn().mockResolvedValue(true)

    render(
      <FileExplorer
        currentPath=""
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        unlockedFolders={new Set()}
        onNavigate={handleNavigate}
        onSelectionChange={vi.fn()}
        onFolderPasswordRequired={handlePasswordPrompt}
      />
    )

    const lockedFolderRow = screen.getByTestId('folder-row-אורחות חיים')
    fireEvent.click(lockedFolderRow)

    expect(handlePasswordPrompt).toHaveBeenCalledWith(mockFolders[1])
  })

  it('renders back button when in a subfolder and navigates to parent folder', () => {
    const handleNavigate = vi.fn()
    render(
      <FileExplorer
        currentPath="עיון/בבא קמא"
        folders={[]}
        files={[]}
        selectedPaths={new Set()}
        onNavigate={handleNavigate}
        onSelectionChange={vi.fn()}
      />
    )

    const backBtn = screen.getByRole('button', { name: /אחורה/ })
    expect(backBtn).toBeInTheDocument()
    fireEvent.click(backBtn)

    expect(handleNavigate).toHaveBeenCalledWith('עיון')
  })

  it('triggers onFileClick directly when clicking on a file and hides checkboxes when showCheckboxes is false', () => {
    const handleFileClick = vi.fn()
    render(
      <FileExplorer
        currentPath=""
        folders={[]}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={vi.fn()}
        onSelectionChange={vi.fn()}
        onFileClick={handleFileClick}
        showCheckboxes={false}
      />
    )

    expect(screen.queryByTestId('select-all-checkbox')).not.toBeInTheDocument()
    expect(screen.getByText('שיעור א - הקדמה.mp3')).toBeInTheDocument()

    // File name container has title attribute with full name
    const nameEl = screen.getByTitle('שיעור א - הקדמה.mp3')
    expect(nameEl).toBeInTheDocument()

    // Click on row triggers onFileClick
    fireEvent.click(screen.getByTestId('file-row-שיעור א - הקדמה.mp3'))
    expect(handleFileClick).toHaveBeenCalledWith(mockFiles[0])
  })

  it('resets search filter when navigating to another folder', () => {
    const { rerender } = render(
      <FileExplorer
        currentPath="תיקייה א"
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={vi.fn()}
        onSelectionChange={vi.fn()}
      />
    )

    const searchInput = screen.getByPlaceholderText('סינון בתיקייה זו...') as HTMLInputElement
    fireEvent.change(searchInput, { target: { value: 'הקדמה' } })
    expect(searchInput.value).toBe('הקדמה')

    // Rerender with new path
    rerender(
      <FileExplorer
        currentPath="תיקייה ב"
        folders={mockFolders}
        files={mockFiles}
        selectedPaths={new Set()}
        onNavigate={vi.fn()}
        onSelectionChange={vi.fn()}
      />
    )

    expect(searchInput.value).toBe('')
  })

  it('correctly sorts files by duration mathematically rather than alphabetically', () => {
    const filesWithDifferentDurations: LessonFile[] = [
      { ...mockFiles[0], fileName: 'A', formattedDuration: '1:05:00' },
      { ...mockFiles[0], fileName: 'B', formattedDuration: '5:30' },
      { ...mockFiles[0], fileName: 'C', formattedDuration: '45:10' },
    ]
    const asc = sortFiles(filesWithDifferentDurations, 'duration', 'asc')
    expect(asc.map((f) => f.fileName)).toEqual(['B', 'C', 'A'])
    const desc = sortFiles(filesWithDifferentDurations, 'duration', 'desc')
    expect(desc.map((f) => f.fileName)).toEqual(['A', 'C', 'B'])
  })
})
