// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { ReactNode, useEffect, useRef, useState } from 'react'

// The buttons look like those of the core modules: flat, rounded, sentence case, semibold.
const button =
  'inline-flex min-h-9 items-center justify-center gap-1.5 rounded-lg px-3 py-1.5 text-sm font-semibold disabled:cursor-not-allowed disabled:opacity-50'

/** Main action: filled in the host's primary colour. */
export const primaryButton = `${button} bg-primary text-white hover:brightness-90`

/** Secondary action: outlined, neutral. */
export const outlinedButton = `${button} border border-[#D5DAE3] bg-white text-gray-900 hover:border-[#9AA3B2] hover:bg-[#F8F9FB]`

/** Destructive action: outlined in red. */
export const dangerButton = `${button} border border-red-300 bg-white text-red-700 hover:bg-red-50`

/** Small variant of the outlined button, for actions in a section header. */
export const smallButton =
  'inline-flex items-center gap-1 rounded-lg border border-[#D5DAE3] bg-white px-2 py-1 text-xs font-semibold text-gray-900 hover:border-[#9AA3B2] hover:bg-[#F8F9FB] disabled:cursor-not-allowed disabled:opacity-50'

/** A text link in the host's primary colour. */
export const linkText = 'text-primary hover:underline disabled:text-gray-400'

/** Small "AAS" badge for elements that have an Asset Administration Shell linked. */
export function AasBadge({ title = 'Verwaltungsschale (AAS) verknüpft' }: { title?: string }) {
  return (
    <span
      title={title}
      className="ml-auto shrink-0 rounded bg-emerald-100 px-1.5 py-0.5 text-[10px] font-semibold tracking-wide text-emerald-800"
    >
      AAS
    </span>
  )
}

export function Hint({ children }: { children: ReactNode }) {
  return <div className="p-4 text-sm text-gray-500">{children}</div>
}

export function ErrorBox({ error, prefix }: { error: unknown; prefix?: string }) {
  const message = error instanceof Error ? error.message : String(error)
  return (
    <div className="m-3 rounded-md border border-red-200 bg-red-50 p-3 text-sm text-red-800">
      {prefix ? `${prefix}: ` : ''}
      {message}
    </div>
  )
}

export function Spinner({ label = 'Lädt…' }: { label?: string }) {
  return (
    <div className="flex items-center gap-2 p-4 text-sm text-gray-500" role="status">
      <span className="h-4 w-4 animate-spin rounded-full border-2 border-gray-300 border-t-primary" />
      {label}
    </div>
  )
}

/** A card with a title bar (the setup view). */
export function Section({ title, children, actions }: { title: string; children: ReactNode; actions?: ReactNode }) {
  return (
    <section className="rounded-lg border border-gray-200 bg-white shadow-sm">
      <header className="flex items-center gap-2 border-b border-gray-100 px-4 py-2.5">
        <h2 className="text-sm font-semibold text-gray-800">{title}</h2>
        <div className="ml-auto flex items-center gap-2">{actions}</div>
      </header>
      <div className="p-4">{children}</div>
    </section>
  )
}

/** Label/value rows; on narrow screens the label sits above its value. */
export function Fields({ rows }: { rows: [string, ReactNode][] }) {
  return (
    <dl className="grid gap-x-4 gap-y-1.5 text-sm max-sm:grid-cols-1 sm:grid-cols-[minmax(7rem,max-content)_minmax(0,1fr)]">
      {rows.map(([label, value]) => (
        <div key={label} className="contents">
          <dt className="text-gray-500">{label}</dt>
          <dd className="text-gray-900 [overflow-wrap:anywhere] max-sm:mb-1">{value ?? '—'}</dd>
        </div>
      ))}
    </dl>
  )
}

/** Collapsed extra content ("Technische Details"), closed by default. */
export function Disclosure({ summary, children }: { summary: string; children: ReactNode }) {
  return (
    <details className="group text-sm">
      <summary className="flex cursor-pointer list-none items-center gap-1 text-gray-500 hover:text-gray-800">
        <span className="inline-block w-3 transition-transform group-open:rotate-90">▸</span>
        {summary}
      </summary>
      <div className="mt-2 pl-4">{children}</div>
    </details>
  )
}

export type MenuItem = { label: string; onSelect?: () => void; href?: string; danger?: boolean }

/**
 * "⋯" button with a small list of actions (plain buttons and links, reachable with Tab); closes on
 * choice, outside click and Escape, and Escape gives the focus back to the button.
 */
export function Menu({ label, items }: { label: string; items: MenuItem[] }) {
  const [open, setOpen] = useState(false)
  const root = useRef<HTMLDivElement>(null)
  const trigger = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!open) return
    root.current?.querySelector<HTMLElement>('[data-menu-item]')?.focus()
    const close = (e: MouseEvent | KeyboardEvent) => {
      if (e instanceof KeyboardEvent) {
        if (e.key !== 'Escape') return
        setOpen(false)
        trigger.current?.focus()
      } else if (!root.current?.contains(e.target as Node)) {
        setOpen(false)
      }
    }
    document.addEventListener('mousedown', close)
    document.addEventListener('keydown', close)
    return () => {
      document.removeEventListener('mousedown', close)
      document.removeEventListener('keydown', close)
    }
  }, [open])

  const itemClass = (danger?: boolean) =>
    `block w-full px-3 py-1.5 text-left text-sm ${danger ? 'text-red-700 hover:bg-red-50' : 'text-gray-800 hover:bg-gray-100'}`

  return (
    <div ref={root} className="relative">
      <button
        ref={trigger}
        type="button"
        aria-label={label}
        aria-haspopup="true"
        aria-expanded={open}
        onClick={() => setOpen((o) => !o)}
        className="rounded-md px-2 py-0.5 text-lg leading-none text-gray-500 hover:bg-gray-100 hover:text-gray-800"
      >
        ⋯
      </button>
      {open && (
        <div className="absolute right-0 z-20 mt-1 min-w-44 rounded-md border border-gray-200 bg-white py-1 shadow-lg">
          {items.map((item) =>
            item.href ? (
              <a key={item.label} data-menu-item href={item.href} target="_blank" rel="noopener noreferrer" onClick={() => setOpen(false)} className={itemClass(item.danger)}>
                {item.label}
              </a>
            ) : (
              <button
                key={item.label}
                data-menu-item
                type="button"
                onClick={() => {
                  setOpen(false)
                  item.onSelect?.()
                }}
                className={itemClass(item.danger)}
              >
                {item.label}
              </button>
            ),
          )}
        </div>
      )}
    </div>
  )
}
