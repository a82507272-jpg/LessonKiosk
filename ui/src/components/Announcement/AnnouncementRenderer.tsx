import * as React from 'react'

export interface AnnouncementRendererProps {
  type?: 'none' | 'text' | 'html' | 'image' | string
  content: string
  title?: string
  className?: string
}

export const AnnouncementRenderer: React.FC<AnnouncementRendererProps> = ({
  type = 'text',
  content,
  title,
  className = '',
}) => {
  if (type === 'none' || !content || !content.trim()) {
    return null
  }

  const isImage = type === 'image' || content.startsWith('data:image/')

  if (isImage) {
    return (
      <div className="flex justify-center items-center py-1">
        <img
          src={content}
          alt={title || 'הודעת מערכת'}
          className="max-h-28 rounded-lg object-contain shadow-xs"
        />
      </div>
    )
  }

  return (
    <div
      className={`prose prose-sm max-w-none text-slate-800 leading-relaxed break-words text-right [&_p]:mb-1.5 [&_h1]:text-lg [&_h2]:text-base [&_h1]:font-bold [&_h2]:font-bold [&_ul]:list-disc [&_ul]:pr-5 [&_ol]:list-decimal [&_ol]:pr-5 [&_b]:font-bold [&_strong]:font-bold [&_i]:italic [&_em]:italic [&_u]:underline ${className}`}
      dangerouslySetInnerHTML={{ __html: content }}
    />
  )
}
