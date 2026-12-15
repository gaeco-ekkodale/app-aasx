// Copyright (c) 2025 Ekkodale GmbH. All rights reserved.
//
// This file is part of the gaeco platform system.
//
// Use of this file is governed by the terms of the license
// in LICENSE.md at the root of this repository.
// Unauthorized copying, modification, distribution, or use of this file,
// via any medium, is strictly prohibited except as expressly permitted
// under that license.

import { ReactNode, useState } from 'react'
import type { BuildingTree, Element } from '../types'
import { AasBadge, Hint } from '../shared/ui'
import { className, classPlural, countAas, elementName, modelId } from '../utils/labels'

/**
 * Elements grouped by type ("Türen", "Fenster", ...), groups and elements sorted by name, so that
 * a storey with a hundred walls, windows and chairs stays readable.
 */
function ElementGroups({
  elements,
  depth,
  selectedId,
  onSelect,
  open,
}: {
  elements: Element[]
  depth: number
  selectedId: string | null
  onSelect: (element: Element) => void
  open: boolean
}) {
  const groups = new Map<string, Element[]>()
  for (const el of elements) {
    const key = classPlural(el.classification) || 'Sonstige'
    groups.set(key, [...(groups.get(key) ?? []), el])
  }
  return (
    <>
      {[...groups.entries()]
        .sort(([a], [b]) => a.localeCompare(b, 'de'))
        .map(([label, items]) => (
          <TreeNode
            key={label}
            label={label}
            kind="Bauteiltyp"
            count={items.length}
            aasCount={countAas(items)}
            depth={depth}
            defaultOpen={open || items.some((e) => e.id === selectedId)}
          >
            {[...items]
              .sort((a, b) => elementName(a.name).localeCompare(elementName(b.name), 'de') || a.name.localeCompare(b.name, 'de'))
              .map((el) => (
                <ElementRow
                  key={el.id}
                  element={el}
                  selected={el.id === selectedId}
                  onSelect={onSelect}
                  depth={depth + 1}
                  // Same family and type: only the model id tells the elements apart.
                  showModelId={items.some((o) => o.id !== el.id && elementName(o.name) === elementName(el.name))}
                />
              ))}
          </TreeNode>
        ))}
    </>
  )
}

/** Storey -> space -> element type -> element tree of a building (GET /api/buildings/{id}/tree). */
export function ElementTree({
  tree,
  selectedId,
  onSelect,
  onlyWithAas,
}: {
  tree: BuildingTree
  selectedId: string | null
  onSelect: (element: Element) => void
  onlyWithAas: boolean
}) {
  const keep = (elements: Element[]) => (onlyWithAas ? elements.filter((e) => e.hasAas) : elements)

  const storeys = tree.storeys
    .map((s) => ({
      ...s,
      elements: keep(s.elements),
      spaces: s.spaces.map((sp) => ({ ...sp, elements: keep(sp.elements) })).filter((sp) => !onlyWithAas || sp.elements.length),
    }))
    .filter((s) => !onlyWithAas || s.elements.length || s.spaces.length)

  if (!storeys.length) {
    return <Hint>{onlyWithAas ? 'In diesem Gebäude hat noch kein Bauteil eine AAS.' : 'Für dieses Gebäude sind keine Geschosse bekannt.'}</Hint>
  }

  return (
    <ul className="py-1 text-sm" role="tree" aria-label="Gebäudestruktur">
      {storeys.map((storey) => {
        const all = [...storey.elements, ...storey.spaces.flatMap((sp) => sp.elements)]
        return (
          <TreeNode
            key={storey.id}
            label={storey.name}
            kind="Geschoss"
            count={all.length}
            aasCount={countAas(all)}
            defaultOpen={onlyWithAas || storeys.length === 1 || all.some((e) => e.id === selectedId)}
          >
            {storey.spaces.map((space) => (
              <TreeNode
                key={space.id}
                label={space.name}
                kind="Raum"
                count={space.elements.length}
                aasCount={countAas(space.elements)}
                defaultOpen={onlyWithAas || space.elements.some((e) => e.id === selectedId)}
                depth={1}
              >
                <ElementGroups elements={space.elements} depth={2} selectedId={selectedId} onSelect={onSelect} open={onlyWithAas} />
              </TreeNode>
            ))}
            <ElementGroups elements={storey.elements} depth={1} selectedId={selectedId} onSelect={onSelect} open={onlyWithAas} />
          </TreeNode>
        )
      })}
    </ul>
  )
}

function TreeNode({
  label,
  kind,
  count,
  aasCount,
  defaultOpen = false,
  depth = 0,
  children,
}: {
  label: string
  kind: string
  count: number
  aasCount: number
  defaultOpen?: boolean
  depth?: number
  children: ReactNode
}) {
  const [open, setOpen] = useState(defaultOpen)
  return (
    <li role="treeitem" aria-expanded={open}>
      <button
        type="button"
        onClick={() => setOpen(!open)}
        className="flex w-full items-center gap-1.5 px-2 py-1 text-left hover:bg-gray-100"
        style={{ paddingLeft: `${0.5 + depth * 1}rem` }}
        title={`${kind}: ${label}`}
      >
        <span className="w-3 text-gray-400">{open ? '▾' : '▸'}</span>
        <span className={depth === 0 ? 'font-medium' : ''}>{label}</span>
        <span className="text-xs text-gray-400">({count})</span>
        {aasCount > 0 && <AasBadge title={`${aasCount} Bauteil(e) mit AAS`} />}
      </button>
      {open && <ul role="group">{children}</ul>}
    </li>
  )
}

export function ElementRow({
  element,
  selected,
  onSelect,
  depth = 0,
  subtitle,
  showModelId = false,
}: {
  element: Element
  selected: boolean
  onSelect: (element: Element) => void
  depth?: number
  /** Second line (class and location); without it the row shows the name only. */
  subtitle?: string
  showModelId?: boolean
}) {
  const id = showModelId ? modelId(element.name) : undefined
  return (
    <li role="treeitem" aria-selected={selected}>
      <button
        type="button"
        onClick={() => onSelect(element)}
        className={`flex w-full items-center gap-2 px-2 py-1 text-left ${
          selected ? 'bg-primary/10 text-gray-900' : 'hover:bg-gray-100'
        }`}
        style={{ paddingLeft: `${1.25 + depth * 1}rem` }}
        title={element.name}
      >
        <span className="min-w-0 flex-1">
          <span className="block truncate">
            {elementName(element.name)}
            {id && <span className="ml-1.5 text-xs text-gray-400">#{id}</span>}
          </span>
          {subtitle !== undefined && (
            <span className="block truncate text-xs text-gray-500">
              {[className(element.classification), subtitle].filter(Boolean).join(' · ')}
            </span>
          )}
        </span>
        {element.hasAas && <AasBadge />}
      </button>
    </li>
  )
}
