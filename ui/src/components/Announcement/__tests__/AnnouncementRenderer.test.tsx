import { describe, it, expect } from 'vitest'
import { render, screen } from '@testing-library/react'
import * as React from 'react'
import { AnnouncementRenderer } from '../AnnouncementRenderer'

describe('AnnouncementRenderer Component', () => {
  it('renders rich HTML content correctly with tags and styles', () => {
    const htmlContent = '<p>שלום <strong>עולם</strong> עם <span style="color: red;">צבע</span></p>'
    const { container } = render(
      <AnnouncementRenderer type="html" content={htmlContent} />
    )

    const strongEl = container.querySelector('strong')
    expect(strongEl).not.toBeNull()
    expect(strongEl?.textContent).toBe('עולם')

    const spanEl = container.querySelector('span')
    expect(spanEl).not.toBeNull()
    expect(spanEl?.getAttribute('style')).toContain('color: red')
  })

  it('renders HTML content even if type is text when tags are present', () => {
    const htmlSnippet = '<h1>כותרת ראשית</h1><ul><li>סעיף ראשון</li></ul>'
    const { container } = render(
      <AnnouncementRenderer type="text" content={htmlSnippet} />
    )

    const h1El = container.querySelector('h1')
    expect(h1El).not.toBeNull()
    expect(h1El?.textContent).toBe('כותרת ראשית')

    const liEl = container.querySelector('li')
    expect(liEl).not.toBeNull()
    expect(liEl?.textContent).toBe('סעיף ראשון')
  })

  it('renders an image when type is image or data:image', () => {
    const dataUri = 'data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=='
    render(
      <AnnouncementRenderer
        type="image"
        content={dataUri}
        title="מודעה מיוחדת"
      />
    )

    const img = screen.getByRole('img')
    expect(img).toBeDefined()
    expect(img.getAttribute('src')).toBe(dataUri)
    expect(img.getAttribute('alt')).toBe('מודעה מיוחדת')
  })

  it('renders nothing when content is empty or type is none', () => {
    const { container: c1 } = render(
      <AnnouncementRenderer type="none" content="<p>תוכן כלשהו</p>" />
    )
    expect(c1.firstChild).toBeNull()

    const { container: c2 } = render(
      <AnnouncementRenderer type="html" content="" />
    )
    expect(c2.firstChild).toBeNull()
  })
})
